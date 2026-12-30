// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4): the files of images through the OpenPMS API: getDocumentFile, and the small pictures of the lists. The program never opens a path of the server for
// them. A file that was read stays in memory for as long as somebody is signed in, up to a limit, and each later use asks only whether it is still that one (If-None-Match); whether the user may have it is
// asked with it each time. For the methods of ImageStore, a patient's folder that is "" says that the file comes from here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbMountItem=OpenPmsDentalBusiness.MountItem;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>All of it waits for the answer, so it is for background threads, or for a window that has said that it waits. Throws ApiException, but where it says otherwise.</summary>
	public static class ImageFiles {
		///<summary>All files in memory together. One that is larger than half of it is not kept.</summary>
		private const long _bytesKept=256L*1024*1024;
		///<summary>The largest file that is read into memory; a video goes to a temporary file, which may be as large as the disk takes.</summary>
		private const long _bytesInMemory=1024L*1024*1024;
		///<summary>One gesture reads the same file more than once (the picture, the signature's hash, the small picture): so long it is not asked about again.</summary>
		private static readonly TimeSpan _timeSpanFresh=TimeSpan.FromSeconds(3);
		private static readonly TimeSpan _timeoutFile=TimeSpan.FromMinutes(2);
		private static readonly TimeSpan _timeoutCopy=TimeSpan.FromMinutes(30);
		private const int _smallPicturesKept=3000;
		private const int _pixelsSmall=100;
		///<summary>By session: who signs in next begins with none.</summary>
		private static readonly ConditionalWeakTable<ApiSession,Kept> _conditionalWeakTableKept=new ConditionalWeakTable<ApiSession,Kept>();

		private sealed class Kept {
			public readonly object Lock=new object();
			public readonly Dictionary<(long docNum,ImageAccess? imageAccess),KeptFile> DictFiles=new Dictionary<(long docNum,ImageAccess? imageAccess),KeptFile>();
			///<summary>"D12" or "M12" with the version of its small picture, and the picture's file.</summary>
			public readonly Dictionary<string,(string version,byte[] bytes)> DictSmall=new Dictionary<string,(string version,byte[] bytes)>();
			public long CountUses;
		}

		private sealed class KeptFile {
			///<summary>Held while it is asked for: who wants the same file meanwhile gets this answer.</summary>
			public readonly object LockAsk=new object();
			public byte[]? Bytes;
			public string ETag="";
			public long TimestampAsked;
			public long Use;
		}

		///<summary>Whether images are read through the API in this build, asked without the API.</summary>
		public static bool IsOn => ApiRouting.IsReadInThisBuild(ApiArea.Images);

		///<summary>For a method that is given the patient's folder: whether its file comes from here.</summary>
		public static bool IsFor(string? patFolder) {
			return string.IsNullOrEmpty(patFolder) && IsOn;
		}

		private static readonly System.Threading.AsyncLocal<long> _asyncLocalAsRead=new System.Threading.AsyncLocal<long>();

		///<summary>Until it is disposed, a file that is still in memory is used as it was read, however long ago: one action that has just read all its files works with those.</summary>
		public static IDisposable UseAsRead() {
			_asyncLocalAsRead.Value++;
			return new AsRead();
		}

		private sealed class AsRead:IDisposable {
			public void Dispose() {
				_asyncLocalAsRead.Value--;
			}
		}

		private static ApiCall MakeCall(ApiOperation apiOperation,string pathName,long key,bool isBackground) {
			return new ApiCall(apiOperation) { PathValues=ImagesCalls.Path(pathName,key),Query=ImageAccess.Current?.ToQuery().ToArray(),IsBackground=isBackground };
		}

		#region A document's file
		///<summary>The file as it is stored; empty when there is none, as reading from the folder answers. Nobody may change the bytes.</summary>
		public static byte[] GetBytes(DbDocument document,bool isBackground=false) {
			if(document==null || document.DocNum<=0) {
				return Array.Empty<byte>();
			}
			ApiSession apiSession=SetupListCalls.GetSession();
			Kept kept=_conditionalWeakTableKept.GetOrCreateValue(apiSession);
			(long docNum,ImageAccess? imageAccess) key=(document.DocNum,ImageAccess.Current);
			KeptFile? keptFile;
			lock(kept.Lock) {
				if(!kept.DictFiles.TryGetValue(key,out keptFile)) {
					keptFile=new KeptFile();
					kept.DictFiles.Add(key,keptFile);
				}
				keptFile.Use=++kept.CountUses;
			}
			lock(keptFile.LockAsk) {
				if(keptFile.Bytes!=null && (_asyncLocalAsRead.Value>0 || Stopwatch.GetElapsedTime(keptFile.TimestampAsked)<_timeSpanFresh)) {
					return keptFile.Bytes;
				}
				ApiCall apiCall=MakeCall(ApiOperations.GetDocumentFile,nameof(DbDocument.DocNum),document.DocNum,isBackground);
				apiCall.Timeout=_timeoutFile;
				if(keptFile.Bytes!=null && keptFile.ETag!="") {
					apiCall.IfNoneMatch=keptFile.ETag;
				}
				byte[] bytes;
				try {
					using MemoryStream memoryStream=new MemoryStream();
					ApiFileAnswer apiFileAnswer=apiSession.SendForFile(apiCall,memoryStream,_bytesInMemory);
					bytes=apiFileAnswer.IsUnchanged ? keptFile.Bytes! : memoryStream.ToArray();
					keptFile.ETag=apiFileAnswer.ETag;
				}
				catch(Exception ex) {
					keptFile.Bytes=null;
					Forget(kept,key,keptFile);
					if(ex is ApiException apiException && apiException.Status==404) {//no file, or the document is gone: whoever shows it says so
						return Array.Empty<byte>();
					}
					throw;
				}
				keptFile.Bytes=bytes;
				keptFile.TimestampAsked=Stopwatch.GetTimestamp();
				MakeRoom(kept,key);
				return bytes;
			}
		}

		private static void Forget(Kept kept,(long docNum,ImageAccess? imageAccess) key,KeptFile keptFile) {
			lock(kept.Lock) {
				if(kept.DictFiles.TryGetValue(key,out KeptFile? keptFileNow) && keptFileNow==keptFile) {
					kept.DictFiles.Remove(key);
				}
			}
		}

		///<summary>Those not used for longest go first.</summary>
		private static void MakeRoom(Kept kept,(long docNum,ImageAccess? imageAccess) keyNew) {
			lock(kept.Lock) {
				if(kept.DictFiles.TryGetValue(keyNew,out KeptFile? keptFile) && keptFile.Bytes?.LongLength>_bytesKept/2) {
					kept.DictFiles.Remove(keyNew);
				}
				long sum=kept.DictFiles.Values.Sum(x => x.Bytes?.LongLength??0);
				foreach(KeyValuePair<(long docNum,ImageAccess? imageAccess),KeptFile> pair in kept.DictFiles.OrderBy(x => x.Value.Use).ToList()) {
					if(sum<=_bytesKept) {
						return;
					}
					if(!pair.Key.Equals(keyNew) && pair.Value.Bytes!=null) {
						sum-=pair.Value.Bytes.LongLength;
						kept.DictFiles.Remove(pair.Key);
					}
				}
			}
		}

		///<summary>A copy of the file on this computer, for what opens a path: a PDF, a video, another program, a file dragged out. It is in the program's temporary folder, which is emptied by the program.
		///isReadOnly: for another program, whose changes would be lost: it then says so when somebody saves. Null when there is no file.</summary>
		public static string? MakeCopy(DbDocument document,bool isReadOnly=false) {
			string path=PrefC.GetRandomTempFile(GetExtension(document.FileName));
			try {
				if(!CopyTo(document,path)) {
					File.Delete(path);
					return null;
				}
			}
			catch(Exception) {
				File.Delete(path);
				throw;
			}
			if(isReadOnly) {
				File.SetAttributes(path,File.GetAttributes(path)|FileAttributes.ReadOnly);
			}
			return path;
		}

		///<summary>MakeCopy with the file's own name, for what shows the name to somebody: the clipboard, a file dragged out. While another program holds the copy of before, the name is a random one.</summary>
		public static string? MakeNamedCopy(DbDocument document) {
			if(!PathInside.IsFileName(document.FileName)) {
				return MakeCopy(document);
			}
			string path=PathInside.GetFilePath(PrefC.GetTempFolderPath(),document.FileName);
			try {
				return CopyTo(document,path) ? path : null;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return MakeCopy(document);
			}
		}

		///<summary>Whether the file was read and is still in memory: a picture that cannot be shown all the same is damaged or too large, not missing.</summary>
		public static bool IsRead(DbDocument document) {
			Kept kept=_conditionalWeakTableKept.GetOrCreateValue(SetupListCalls.GetSession());
			lock(kept.Lock) {
				return kept.DictFiles.TryGetValue((document.DocNum,ImageAccess.Current),out KeptFile? keptFile) && keptFile.Bytes?.Length>0;
			}
		}

		///<summary>The size of a file that was read and is still in memory. Null for any other: nobody waits for a file to be told its size.</summary>
		public static long? GetSizeRead(DbDocument document) {
			Kept kept=_conditionalWeakTableKept.GetOrCreateValue(SetupListCalls.GetSession());
			lock(kept.Lock) {
				return kept.DictFiles.TryGetValue((document.DocNum,ImageAccess.Current),out KeptFile? keptFile) && keptFile.Bytes?.Length>0 ? keptFile.Bytes.LongLength : (long?)null;
			}
		}

		///<summary>Writes the file to path; a file that is there is replaced once the new one is here whole. False when the document has none.</summary>
		public static bool CopyTo(DbDocument document,string path) {
			string pathPart=path+".part";
			ApiCall apiCall=MakeCall(ApiOperations.GetDocumentFile,nameof(DbDocument.DocNum),document.DocNum,isBackground:false);
			apiCall.Timeout=_timeoutCopy;
			try {
				using(FileStream fileStream=new FileStream(pathPart,FileMode.Create,FileAccess.ReadWrite,FileShare.None,81920)) {
					SetupListCalls.GetSession().SendForFile(apiCall,fileStream,long.MaxValue);
				}
				File.Move(pathPart,path,overwrite:true);
				return true;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return false;
			}
			finally {
				File.Delete(pathPart);//nothing when it was moved
			}
		}

		///<summary>The file of a record that is no document: an EOB, the scan of an amendment. Empty when there is none. It is not kept.</summary>
		public static byte[] ReadFile(ApiOperation apiOperation,string pathName,long key) {
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=ImagesCalls.Path(pathName,key),Timeout=_timeoutFile };
			try {
				using MemoryStream memoryStream=new MemoryStream();
				SetupListCalls.GetSession().SendForFile(apiCall,memoryStream,_bytesInMemory);
				return memoryStream.ToArray();
			}
			catch(ApiException ex) when(ex.Status==404) {
				return Array.Empty<byte>();
			}
		}

		///<summary>A copy of such a file on this computer, in the program's temporary folder; the ending is that of its stored name.</summary>
		public static string WriteCopy(byte[] arrayBytes,string? fileName) {
			string path=PrefC.GetRandomTempFile(GetExtension(fileName));
			File.WriteAllBytes(path,arrayBytes);
			return path;
		}

		///<summary>Of a stored name only a plain ending is used.</summary>
		internal static string GetExtension(string? fileName) {
			int idx=fileName?.LastIndexOf('.')??-1;
			string extension=idx<0 ? "" : fileName!.Substring(idx+1);
			return extension.Length>0 && extension.Length<=10 && extension.All(char.IsAsciiLetterOrDigit) ? "."+extension.ToLowerInvariant() : ".bin";
		}
		#endregion A document's file

		#region Whole pictures
		///<summary>ImageHelper.GetBitmapOfDocumentFromDb. Null when it is gone or its file is no picture.</summary>
		///<param name="isForScreen">PII-MASK: the texts written onto it without what this user may not see.</param>
		public static Bitmap? GetBitmapOfDocument(long docNum,long patNum,bool isWithDrawings=true,bool isForScreen=false) {
			ImageViewData? imageViewData=ImageViewReads.Get(docNum,0,patNum);
			return imageViewData==null ? null : MakeBitmap(imageViewData,isWithDrawings,isForScreen);
		}

		private static Bitmap? MakeBitmap(ImageViewData imageViewData,bool isWithDrawings,bool isForScreen=false) {
			DbDocument document=imageViewData.Document!;
			using Bitmap? bitmapShowing=ImageHelper.LoadBitmap(document,"",imageViewData.GetAdjust(document.DocNum)?.ToSettings());
			if(bitmapShowing==null) {
				return null;
			}
			ImageHelper.ConvertCropIfNeeded(document,bitmapShowing,doSave:false);
			List<OpenPmsDentalBusiness.ImageDraw> listImageDraws=isWithDrawings ? imageViewData.ListImageDraws.ToList() : new List<OpenPmsDentalBusiness.ImageDraw>();
			return ImageHelper.GetBitmapOfDocument(document,bitmapShowing,isForScreen ? ImageHelper.GetShown(null!,document.PatNum,listImageDraws) : listImageDraws);
		}

		///<summary>As a sheet prints an image: cropped, turned, with its window and filters; the drawings are on a DICOM image only. Nulls when it is gone or its file is no picture.</summary>
		public static (Bitmap? bitmap,ImageFormat? imageFormat) GetBitmapForPaper(long docNum) {
			ImageViewData? imageViewData=docNum<=0 ? null : ImageViewReads.Get(docNum,0,0);
			if(imageViewData==null) {
				return (null,null);
			}
			DbDocument document=imageViewData.Document!;
			if(ImageHelper.IsDicomPath(document.FileName)) {
				return (MakeBitmap(imageViewData,isWithDrawings:true),ImageFormat.Jpeg);
			}
			byte[] arrayBytes=GetBytes(document);
			if(arrayBytes.Length==0) {
				return (null,null);
			}
			try {
				using Bitmap bitmap=PictureFile.Open(arrayBytes);
				return (ImageHelper.ApplyDocumentSettingsToImage(document,bitmap,ImageSettingFlags.ALL,imageViewData.GetAdjust(docNum)?.ToSettings()!),bitmap.RawFormat);
			}
			catch(Exception ex) when(PictureFile.IsNotOpened(ex)) {
				return (null,null);
			}
		}

		///<summary>MountHelper.GetBitmapOfMountFromDb. Null when it is gone. patient: whose name the mount's texts can have; null: asked for when there is such a text. listDocumentsDicomUnreadable: as there, for a mount that is sent with a claim.</summary>
		public static Bitmap? GetBitmapOfMount(long mountNum,OpenPmsDentalBusiness.Patient? patient,List<DbDocument>? listDocumentsDicomUnreadable=null,bool isForScreen=false) {
			ImageViewData? imageViewData=ImageViewReads.Get(0,mountNum,patient?.PatNum??0);
			if(imageViewData==null) {
				return null;
			}
			List<DbMountItem> listMountItems=imageViewData.ListMountItems.ToList();
			OpenPmsDentalBusiness.Patient? patientRead=patient??(listMountItems.Exists(x => (x.TextShowing??"").Contains('[')) ? Patients.GetPat(imageViewData.Mount!.PatNum) : null);
			patient=patientRead??new OpenPmsDentalBusiness.Patient { PatNum=imageViewData.Mount!.PatNum };
			List<DbDocument?> listDocuments=imageViewData.GetDocumentsOfItems(listMountItems).ToList();
			if(listDocumentsDicomUnreadable!=null) {
				foreach(DbDocument? document in listDocuments) {
					if(document!=null && ClaimAttachDicom.IsDicomFileName(document.FileName)) {
						GetBytes(document);//an API that does not answer is said as that, and not as a file that cannot be read
					}
				}
			}
			List<OpenPmsDentalBusiness.ImageDraw> listImageDraws=imageViewData.ListImageDraws.ToList();
			if(isForScreen) {//PII-MASK
				(listMountItems,listImageDraws)=MountHelper.GetShown(patientRead!,imageViewData.Mount!.PatNum,listMountItems,listImageDraws);
			}
			return MountHelper.GetBitmapOfMount(imageViewData.Mount!,patient,listMountItems,listDocuments!,listImageDraws,"",listDocumentsDicomUnreadable!,isCropSaved:false);
		}
		#endregion Whole pictures

		#region Small pictures
		///<summary>The small picture of a row of a list, 100 by 100, a new bitmap; for a background thread. hasSmall and version: as the list's answer says them (ImagesTable), "" for not said. One that is
		///missing is made here from the image and given to the API, for whoever shows it next. "Not available" when there is none to make, and when the API does not answer.</summary>
		public static Bitmap GetSmallPicture(long docNum,long mountNum,long patNum,string fileName,string hasSmall,string version) {
			try {
				Bitmap? bitmap=hasSmall=="0" ? null : ReadSmall(docNum,mountNum,version);
				if(bitmap==null && docNum>0 && ImageHelper.IsPicture(fileName)) {
					bitmap=MakeSmall(docNum,patNum);
				}
				return bitmap??Documents.NoAvailablePhoto();
			}
			catch(ApiException ex) {
				ApiLog.Write("Images: a small picture was not read: "+ex.ToLogLine());
				return Documents.NoAvailablePhoto();
			}
		}

		private static Bitmap? ReadSmall(long docNum,long mountNum,string version) {
			ApiSession apiSession=SetupListCalls.GetSession();
			Kept kept=_conditionalWeakTableKept.GetOrCreateValue(apiSession);
			string key=(docNum>0 ? "D"+docNum : "M"+mountNum);
			(string version,byte[] bytes) small;
			lock(kept.Lock) {
				kept.DictSmall.TryGetValue(key,out small);
			}
			if(small.bytes==null || version=="" || small.version!=version) {
				ApiCall apiCall=docNum>0 ? MakeCall(ApiOperations.GetDocumentThumbnail,nameof(DbDocument.DocNum),docNum,isBackground:true)
					: MakeCall(ApiOperations.GetMountThumbnail,nameof(Mount.MountNum),mountNum,isBackground:true);
				if(small.bytes!=null && small.version!="") {
					apiCall.IfNoneMatch=small.version;
				}
				using MemoryStream memoryStream=new MemoryStream();
				try {
					ApiFileAnswer apiFileAnswer=apiSession.SendForFile(apiCall,memoryStream,ApiTransport.MaxAnswerBytes);
					if(!apiFileAnswer.IsUnchanged) {
						small=(apiFileAnswer.ETag,memoryStream.ToArray());
					}
				}
				catch(ApiException ex) when(ex.Status==404) {
					return null;
				}
				lock(kept.Lock) {
					if(kept.DictSmall.Count>=_smallPicturesKept) {
						kept.DictSmall.Clear();
					}
					kept.DictSmall[key]=small;
				}
			}
			try {
				using MemoryStream memoryStreamSmall=new MemoryStream(small.bytes!,writable:false);
				using Bitmap bitmapFile=new Bitmap(memoryStreamSmall);
				return new Bitmap(bitmapFile);
			}
			catch(ArgumentException) {//no picture
				return null;
			}
		}

		///<summary>As Documents.GetThumbnail makes one, with the image's filters. Null when its file is missing or cannot be read.</summary>
		private static Bitmap? MakeSmall(long docNum,long patNum) {
			ImageViewData? imageViewData=ImageViewReads.Get(docNum,0,patNum,isBackground:true);
			if(imageViewData==null) {
				return null;
			}
			DbDocument document=imageViewData.Document!;
			Bitmap bitmap;
			try {
				using Bitmap? bitmapWhole=ImageHelper.LoadBitmap(document,"",imageViewData.GetAdjust(docNum)?.ToSettings());
				if(bitmapWhole==null) {
					return null;
				}
				ImageHelper.ConvertCropIfNeeded(document,bitmapWhole,doSave:false);
				using Bitmap bitmapCropped=ImageHelper.ApplyDocumentSettingsToImage(document,bitmapWhole,ImageSettingFlags.CROP|ImageSettingFlags.FLIP|ImageSettingFlags.ROTATE,imageAdjustSettings:null);//LoadBitmap applied them
				bitmap=ImageHelper.GetBitmapSquare(bitmapCropped,_pixelsSmall);
			}
			catch(Exception ex) when(!(ex is ApiException)) {//a damaged file, or too large for the memory that is left
				ApiLog.Write("Images: a small picture was not made: "+ex.GetType().Name);
				return null;
			}
			if(ImageAccess.Current==null) {
				SendSmall(ApiOperations.SaveDocumentThumbnail,nameof(DbDocument.DocNum),docNum,imageViewData.GetETag(docNum),bitmap);
			}
			return bitmap;
		}

		///<summary>Gives the API the small picture of what a display shows now, behind the screen; bitmap stays the caller's. When the image was changed since, the API refuses it, and the next list makes one.</summary>
		public static void KeepSmallPicture(long docNum,long mountNum,long patNum,Bitmap bitmap) {
			Bitmap bitmapCopy=new Bitmap(bitmap);
			ImagesCalls.Background.Run(() => {
				using(ImageAccess.Use(null))
				using(bitmapCopy) {
					ImageViewData? imageViewData=ImageViewReads.Get(docNum,mountNum,patNum,isBackground:true);
					if(imageViewData==null) {
						return;
					}
					if(docNum>0) {
						SendSmall(ApiOperations.SaveDocumentThumbnail,nameof(DbDocument.DocNum),docNum,imageViewData.GetETag(docNum),bitmapCopy);
					}
					else {
						SendSmall(ApiOperations.SaveMountThumbnail,nameof(Mount.MountNum),mountNum,imageViewData.ETagMount,bitmapCopy);
					}
				}
			});
		}

		///<summary>Nobody waits for it and nobody misses it.</summary>
		private static void SendSmall(ApiOperation apiOperation,string pathName,long key,string eTag,Bitmap bitmap) {
			if(eTag=="") {
				return;
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Jpeg);
			try {
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=ImagesCalls.Path(pathName,key),IfMatch=eTag,IsBackground=true,Body=new JsonObject { ["Picture"]=Convert.ToBase64String(memoryStream.ToArray()) } };
				SetupListCalls.GetSession().Send<ApiEmpty>(apiCall);
			}
			catch(ApiException ex) {
				ApiLog.Write("Images: a small picture was not kept: "+ex.ToLogLine());
			}
		}
		#endregion Small pictures
	}
}
