// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): Attach Images and the files of a claim's attachments through the OpenPMS API, compared with the same patient read from the scratch database and the
// images folder: the list with its folders, dates and teeth, and the files that the claim gets. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using Claim=OpenPmsDentalBusiness.Claim;
using Document=OpenPmsDentalBusiness.Document;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimAttachReadTests {
		private const long CLAIM_NUM=8801;
		private static string _dbName="";
		private string _folderTemp="";
		private ImagesDb _imagesDb=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ScratchDb.GetSkipReason()!=null) {
				return;
			}
			ClearPrefs();
			_dbName=ScratchDb.NewName();
			ScratchDb.Create(_dbName);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_dbName!="") {
				ScratchDb.Drop(_dbName);
			}
		}

		private static void ClearPrefs() {
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_dbName=="") {
				Assert.Inconclusive(ScratchDb.GetSkipReason()??"No database.");
			}
			ClearPrefs();
			_folderTemp=Directory.CreateTempSubdirectory("OpmsClaimAttach").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_imagesDb=new ImagesDb(Path.Combine(_folderTemp,"Images"));
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			if(_folderTemp!="") {
				LocalWindowSizes.PathOverride=null;
				GC.Collect();
				GC.WaitForPendingFinalizers();//a bitmap can hold its file
				for(int i=0;Directory.Exists(_folderTemp);i++) {
					try {
						Directory.Delete(_folderTemp,recursive:true);
					}
					catch(Exception ex) when(i<20 && (ex is IOException || ex is UnauthorizedAccessException)) {
						Thread.Sleep(100);
					}
				}
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}
		#endregion The practice

		#region The rig
		private sealed class AttachRig:IDisposable {
			private readonly SynchronizationContext? _synchronizationContextWas=SynchronizationContext.Current;
			private readonly PatientsKit? _kit;
			private readonly ImagesPractice? _practice;
			///<summary>What uploadClaimAttach got.</summary>
			public readonly List<(JsonObject record,byte[] file)> ListGiven=new List<(JsonObject,byte[])>();
			///<summary>What getClaimAttachFile answers, by number.</summary>
			public readonly Dictionary<long,byte[]> DictFiles=new Dictionary<long,byte[]>();
			///<summary>Of the refusal in place of an upload's answer, "" for none.</summary>
			public string CodeRefused="";
			///<summary>What was asked, in its order.</summary>
			public List<string> TakeRequests() => _kit!.TakeRequests();
			public string NameAnswered="";

			public AttachRig(ImagesDb imagesDb,bool isApi) {
				WindowsFormsSynchronizationContext.AutoInstall=false;//what an await comes back to, as inside the program's own message loop
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				ScratchDb.Connect(_dbName);
				if(isApi) {
					_kit=new PatientsKit();
					_practice=new ImagesPractice(_kit.Server,imagesDb.Read);
					byte[] bytesSmall=ImagesDb.MakePicture(100,100,Color.Teal);
					imagesDb.Read().Documents.ForEach(x => _practice.DictSmall["D"+x.DocNum]=bytesSmall);
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=_kit.Server.FuncRaw;
					_kit.Server.FuncRaw=x => AnswerFile(x)??funcRaw!(x);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Claims;
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Claims;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
			}

			private static FakeRawAnswer MakeAnswer(int status,JsonObject jsonObject) {
				return new FakeRawAnswer { Status=status,ContentType=status<400 ? "application/json" : "application/problem+json",Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
			}

			private static FakeRawAnswer MakeProblem(int status,string code) {
				return MakeAnswer(status,new JsonObject { ["type"]="about:blank",["title"]="Not possible.",["status"]=status,["code"]=code });
			}

			private FakeRawAnswer? AnswerFile(RecordedRequest recordedRequest) {
				string path=recordedRequest.PathAndQuery.Split('?')[0];
				if(recordedRequest.Method=="POST" && path=="/api/v1/claimattaches/Files") {
					if(CodeRefused!="") {
						return MakeProblem(409,CodeRefused);
					}
					Dictionary<string,(string contentType,byte[] bytes)> dictParts=FakeCommApi.ParseMultipart(recordedRequest.GetHeader("Content-Type"),recordedRequest.BodyBytes);
					JsonObject record=JsonNode.Parse(Encoding.UTF8.GetString(dictParts["Attach"].bytes))!.AsObject();
					ListGiven.Add((record,dictParts["File"].bytes));
					string actualFileName=NameAnswered!="" ? NameAnswered : "Out/20260506_"+ListGiven.Count.ToString(CultureInfo.InvariantCulture)+Path.GetExtension((string)record["DisplayedFileName"]!);
					return MakeAnswer(200,new JsonObject { ["ActualFileName"]=actualFileName,["FileKey"]=record["FileKey"]!.DeepClone(),["Path"]="EmailAttachments/"+actualFileName,["Sha256"]=record["Sha256"]!.DeepClone(),
						["Size"]=dictParts["File"].bytes.Length });
				}
				string[] arrayParts=path.Split('/');
				if(recordedRequest.Method=="GET" && path.StartsWith("/api/v1/claimattaches/",StringComparison.Ordinal) && path.EndsWith("/File",StringComparison.Ordinal)) {
					return DictFiles.TryGetValue(long.Parse(arrayParts[4],CultureInfo.InvariantCulture),out byte[]? bytes)
						? bytes.Length==0 ? MakeProblem(404,"file_missing") : new FakeRawAnswer { Status=200,ContentType="application/octet-stream",Body=bytes } : MakeProblem(404,"not_found");
				}
				return null;
			}

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			///<summary>Attach Images far off the screen, with its list.</summary>
			public FormImageSelectClaimAttach Open(long patNum) {
				FormImageSelectClaimAttach formImageSelectClaimAttach=new FormImageSelectClaimAttach { PatNum=patNum,ClaimNum=CLAIM_NUM,CanAttachTxt=true,CanAttachPdf=true,IsTextAsPdf=true,
					StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				formImageSelectClaimAttach.Show();
				WaitUntil(() => GetPicker(formImageSelectClaimAttach).ListTiles.Count>0,"the list");
				return formImageSelectClaimAttach;
			}

			public static ThumbnailPicker GetPicker(FormImageSelectClaimAttach formImageSelectClaimAttach) {
				return WindowRig.Get<ThumbnailPicker>(formImageSelectClaimAttach,"thumbnailPicker");
			}

			public static void Attach(FormImageSelectClaimAttach formImageSelectClaimAttach,params Document[] arrayDocuments) {
				ThumbnailPicker thumbnailPicker=GetPicker(formImageSelectClaimAttach);
				thumbnailPicker.SetSelected(thumbnailPicker.ListTiles.Where(x => arrayDocuments.Any(y => y.DocNum==((Document)x.Tag!).DocNum)));
				WindowRig.Call(formImageSelectClaimAttach,"AttachSelected");
			}

			public void Dispose() {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				_kit?.Dispose();
				SynchronizationContext.SetSynchronizationContext(_synchronizationContextWas);
				WindowsFormsSynchronizationContext.AutoInstall=true;
			}
		}

		private static void AssertSamePicture(byte[] arrayExpected,byte[] arrayActual,string what) {
			using MemoryStream memoryStreamExpected=new MemoryStream(arrayExpected);
			using MemoryStream memoryStreamActual=new MemoryStream(arrayActual);
			using Bitmap bitmapExpected=new Bitmap(memoryStreamExpected);
			using Bitmap bitmapActual=new Bitmap(memoryStreamActual);
			Assert.AreEqual(bitmapExpected.Size,bitmapActual.Size,what);
			for(int x=0;x<bitmapExpected.Width;x++) {
				for(int y=0;y<bitmapExpected.Height;y++) {
					if(bitmapExpected.GetPixel(x,y)!=bitmapActual.GetPixel(x,y)) {
						Assert.Fail(what+": pixel "+x+","+y+" is "+bitmapActual.GetPixel(x,y)+", expected "+bitmapExpected.GetPixel(x,y));
					}
				}
			}
		}
		#endregion The rig

		#region Attach Images
		///<summary>The folders in their order, and of each image its date and its teeth, also those of its place in a mount.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheList_IsTheSame_FromTheDatabase_AndFromTheApi() {
			DataCore.NonQ("UPDATE mountitem SET ToothNumbers='30,31' WHERE MountItemNum="+POut.Long(_imagesDb.MountItems[0].MountItemNum));
			WindowRig.Run(() => {
				List<string>[] arrayTiles=new List<string>[2];
				foreach(bool isApi in new[] { false,true }) {
					using AttachRig attachRig=new AttachRig(_imagesDb,isApi);
					using FormImageSelectClaimAttach formImageSelectClaimAttach=attachRig.Open(_imagesDb.Anna.PatNum);
					arrayTiles[isApi ? 1 : 0]=AttachRig.GetPicker(formImageSelectClaimAttach).ListTiles.Select(x => ((Document)x.Tag!).DocNum+" "+x.Line1+" "+x.Line2).ToList();
					formImageSelectClaimAttach.Close();
				}
				Assert.AreEqual(string.Join("\n",arrayTiles[0]),string.Join("\n",arrayTiles[1]));
				Assert.IsTrue(arrayTiles[0].Exists(x => x.EndsWith("30,31",StringComparison.Ordinal)),string.Join("\n",arrayTiles[0]));
			});
		}

		///<summary>As the Images module shows them: one cropped, turned, mirrored and brightened, one as it is; a text as a PDF.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsAttached_IsTheSame_AndIsGivenToTheApi() {
			WindowRig.Run(() => {
				List<(string name,byte[] file)>[] arrayFiles=new[] { new List<(string,byte[])>(),new List<(string,byte[])>() };
				string folderAttach=EmailAttaches.GetAttachPath();
				foreach(bool isApi in new[] { false,true }) {
					using AttachRig attachRig=new AttachRig(_imagesDb,isApi);
					using FormImageSelectClaimAttach formImageSelectClaimAttach=attachRig.Open(_imagesDb.Anna.PatNum);
					int countFilesBefore=Directory.GetFiles(folderAttach).Length;
					AttachRig.Attach(formImageSelectClaimAttach,_imagesDb.Photo,_imagesDb.Original,_imagesDb.Text);
					Assert.AreEqual(3,formImageSelectClaimAttach.ListAttached.Count);
					foreach(FormImageSelectClaimAttach.AttachedPicture attachedPicture in formImageSelectClaimAttach.ListAttached) {
						arrayFiles[isApi ? 1 : 0].Add((attachedPicture.ClaimAttach.DisplayedFileName+" "+attachedPicture.ImgType+" "+Path.GetExtension(attachedPicture.ClaimAttach.ActualFileName),
							isApi ? attachedPicture.FileBytes : File.ReadAllBytes(Path.Combine(folderAttach,attachedPicture.ClaimAttach.ActualFileName))));
					}
					Assert.AreEqual(isApi ? countFilesBefore : countFilesBefore+3,Directory.GetFiles(folderAttach).Length,"The folder is not used beside the API.");
					if(isApi) {
						CollectionAssert.AreEqual(formImageSelectClaimAttach.ListAttached.Select(x => x.FileBytes.Length).ToArray(),attachRig.ListGiven.Select(x => x.file.Length).ToArray());
						Assert.IsTrue(attachRig.ListGiven.TrueForAll(x => (long)x.record["ClaimNum"]! ==CLAIM_NUM));
					}
				}
				CollectionAssert.AreEqual(arrayFiles[0].Select(x => x.name).ToArray(),arrayFiles[1].Select(x => x.name).ToArray());
				for(int i=0;i<3;i++) {
					if(arrayFiles[0][i].name.EndsWith(".pdf",StringComparison.Ordinal)) {
						Assert.AreEqual("%PDF",Encoding.ASCII.GetString(arrayFiles[1][i].file,0,4));
						continue;
					}
					AssertSamePicture(arrayFiles[0][i].file,arrayFiles[1][i].file,arrayFiles[0][i].name);
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ARefusedFile_IsSaid_AndNotAttached() {
			List<string> listMessages=WindowRig.Run(() => {
				using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true) { CodeRefused="files_not_accepted" };
				using FormImageSelectClaimAttach formImageSelectClaimAttach=attachRig.Open(_imagesDb.Anna.PatNum);
				AttachRig.Attach(formImageSelectClaimAttach,_imagesDb.Original,_imagesDb.Missing);
				Assert.AreEqual(0,formImageSelectClaimAttach.ListAttached.Count);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.Exists(x => x.Contains("The file could not be stored, so it was not attached.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.Exists(x => x.Contains("The file of this image cannot be found.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}
		#endregion Attach Images

		#region The picker for DentalXChange
		///<summary>An X-ray of 16 bits, brighter to the right.</summary>
		private static byte[] MakeDicom(int width,int height) {
			static byte[] Element(ushort group,ushort element,string type,byte[] value) {
				byte[] padded=value.Length%2==0 ? value : value.Append((byte)(type=="UI" ? 0 : 32)).ToArray();
				byte[] length=type=="OB" || type=="OW" ? new byte[2].Concat(BitConverter.GetBytes((uint)padded.Length)).ToArray() : BitConverter.GetBytes((ushort)padded.Length);
				return BitConverter.GetBytes(group).Concat(BitConverter.GetBytes(element)).Concat(Encoding.ASCII.GetBytes(type)).Concat(length).Concat(padded).ToArray();
			}
			static byte[] Short(int value) => BitConverter.GetBytes((ushort)value);
			static byte[] Text(string value) => Encoding.ASCII.GetBytes(value);
			byte[] pixels=Enumerable.Range(0,width*height).SelectMany(x => Short(x%width*(65535/width))).ToArray();
			byte[] meta=Element(2,1,"OB",new byte[] { 0,1 }).Concat(Element(2,2,"UI",Text("1.2.840.10008.5.1.4.1.1.1.3"))).Concat(Element(2,3,"UI",Text("2.25.1234567890")))
				.Concat(Element(2,0x10,"UI",Text("1.2.840.10008.1.2.1"))).ToArray();
			return new byte[128].Concat(Text("DICM")).Concat(Element(2,0,"UL",BitConverter.GetBytes((uint)meta.Length))).Concat(meta)
				.Concat(Element(8,0x16,"UI",Text("1.2.840.10008.5.1.4.1.1.1.3"))).Concat(Element(8,0x18,"UI",Text("2.25.1234567890"))).Concat(Element(0x28,2,"US",Short(1)))
				.Concat(Element(0x28,4,"CS",Text("MONOCHROME2"))).Concat(Element(0x28,0x10,"US",Short(height))).Concat(Element(0x28,0x11,"US",Short(width))).Concat(Element(0x28,0x100,"US",Short(16)))
				.Concat(Element(0x28,0x101,"US",Short(16))).Concat(Element(0x28,0x102,"US",Short(15))).Concat(Element(0x28,0x103,"US",Short(0))).Concat(Element(0x7FE0,0x10,"OW",pixels)).ToArray();
		}

		private static byte[] ToPng(Image image) {
			using MemoryStream memoryStream=new MemoryStream();
			image.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Png);
			return memoryStream.ToArray();
		}

		private static List<string> GetRows(WpfControls.UI.ImageSelector imageSelector) {
			return WindowRig.Get<System.Collections.IEnumerable>(imageSelector,"_listNodeObjTags").Cast<object>()
				.Select(x => string.Join(" ",new[] { "DocNum","MountNum","Description" }.Select(y => x.GetType().GetField(y)!.GetValue(x)))).ToList();
		}

		///<summary>The list, the name that is proposed and the picture of each: a picture with its crop and drawings, a DICOM X-ray with its crop, a PDF's sign, and a mount.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePickerForDentalXChange_ShowsTheSame() {
			Document documentDicom=_imagesDb.Add(_imagesDb.Anna,"Xray12.dcm",_imagesDb.DefXrays,ImageType.Radiograph,MakeDicom(60,40),
				x => { x.Description="16-bit X-ray";x.CropX=5;x.CropY=5;x.CropW=40;x.CropH=20;x.WindowingMin=30;x.WindowingMax=200; });
			Document documentPdf=_imagesDb.Add(_imagesDb.Anna,"Letter13.pdf",_imagesDb.DefPhotos,ImageType.Document,Encoding.ASCII.GetBytes("%PDF-1.4 sample %%EOF"));
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			List<byte[]>[] arrayPictures=new[] { new List<byte[]>(),new List<byte[]>() };
			List<string> listMessages=WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					using AttachRig attachRig=new AttachRig(_imagesDb,isApi);
					using FormImagePickerDXC formImagePickerDXC=new FormImagePickerDXC { PatientCur=_imagesDb.Anna,ClaimCur=new Claim { ClaimNum=CLAIM_NUM,PatNum=_imagesDb.Anna.PatNum } };
					Assert.AreNotEqual(IntPtr.Zero,formImagePickerDXC.Handle);//not shown: the window asks DentalXChange about the claim when it opens
					WpfControls.UI.ImageSelector imageSelector=WindowRig.Get<WpfControls.UI.ImageSelector>(formImagePickerDXC,"_imageSelector");
					PictureBox pictureBox=WindowRig.Get<PictureBox>(formImagePickerDXC,"pictureBox");
					Control textFileName=WindowRig.Get<Control>(formImagePickerDXC,"textFileName");
					WindowRig.Call(formImagePickerDXC,"FillTree");
					AttachRig.WaitUntil(() => imageSelector.GetRow(EnumImageNodeType.Document,documentDicom.DocNum)!=null,"the list");
					arrayTexts[isApi ? 1 : 0].AddRange(GetRows(imageSelector));
					foreach((long docNum,long mountNum) in new[] { (_imagesDb.Photo.DocNum,0L),(documentDicom.DocNum,0L),(documentPdf.DocNum,0L),(0L,_imagesDb.Mount.MountNum) }) {
						pictureBox.Image?.Dispose();
						pictureBox.Image=null;
						imageSelector.SetSelected(mountNum>0 ? EnumImageNodeType.Mount : EnumImageNodeType.Document,mountNum>0 ? mountNum : docNum);
						WindowRig.Call(formImagePickerDXC,"imageSelector_SelectionChangeCommitted");
						AttachRig.WaitUntil(() => pictureBox.Image!=null,"the picture of "+docNum+" "+mountNum);
						arrayTexts[isApi ? 1 : 0].Add(textFileName.Text);
						arrayPictures[isApi ? 1 : 0].Add(ToPng(pictureBox.Image!));
					}
				}
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(string.Join("\n",arrayTexts[0]),string.Join("\n",arrayTexts[1]));
			CollectionAssert.AreEqual(new[] { "Sample photo","16-bit X-ray","Attachment","Two bitewings" },arrayTexts[1].TakeLast(4).ToArray());
			for(int i=0;i<4;i++) {
				AssertSamePicture(arrayPictures[0][i],arrayPictures[1][i],"Picture "+i);
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhatIsSentToDentalXChange_IsTheSame_OrItIsSaidWhyNot() {
			Document documentDicom=_imagesDb.Add(_imagesDb.Anna,"Xray12.dcm",_imagesDb.DefXrays,ImageType.Radiograph,MakeDicom(60,40),x => { x.CropX=5;x.CropY=5;x.CropW=40;x.CropH=20;x.DegreesRotated=90; });
			ImagesDb.AddDraw(documentDicom.DocNum,0,ImageDrawType.Line,"5,5;40,30","");
			Document documentDamaged=_imagesDb.Add(_imagesDb.Anna,"Xray14.dcm",_imagesDb.DefXrays,ImageType.Radiograph,new byte[] { 1,2,3 });
			byte[] bytesPdf=Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF");
			Document documentPdf=_imagesDb.Add(_imagesDb.Anna,"Letter13.PDF",_imagesDb.DefPhotos,ImageType.Document,bytesPdf);
			string folder=_imagesDb.GetFolder(_imagesDb.Anna);
			byte[] bytesPhoto;
			byte[] bytesDicom;
			byte[] bytesMount;
			byte[] bytesFile;
			using(AttachRig attachRig=new AttachRig(_imagesDb,isApi:false)) {
				using Bitmap bitmapPhoto=ImageHelper.GetBitmapOfDocumentFromDb(_imagesDb.Photo.DocNum);
				bytesPhoto=ToPng(bitmapPhoto);
				using Bitmap bitmapDicom=ClaimAttachDicomL.GetBitmapForDocument(null,documentDicom,folder,doIncludeDrawings:true);
				bytesDicom=ToPng(bitmapDicom);
				using Bitmap bitmapMount=MountHelper.GetBitmapOfMountFromDb(_imagesDb.Mount.MountNum,new List<Document>());
				bytesMount=ToPng(bitmapMount);
				using Bitmap bitmapFile=ClaimAttachDicomL.GetBitmapForFile(null,_imagesDb.Anna,CLAIM_NUM,Path.Combine(folder,"Xray12.dcm"));
				bytesFile=ToPng(bitmapFile);
			}
			using(AttachRig attachRig=new AttachRig(_imagesDb,isApi:true)) {
				ClaimSendPicture Read(long docNum,long mountNum=0) => ClaimAttachPictureReads.ReadToSend(_imagesDb.Anna,CLAIM_NUM,docNum,mountNum);
				ClaimSendPicture photo=Read(_imagesDb.Photo.DocNum);
				AssertSamePicture(bytesPhoto,ToPng(photo.Bitmap!),"The photo");
				Assert.AreEqual((_imagesDb.Photo.FileName,false),(photo.FileName,photo.IsDicom));
				ClaimSendPicture dicom=Read(documentDicom.DocNum);
				AssertSamePicture(bytesDicom,ToPng(dicom.Bitmap!),"The X-ray");
				Assert.IsTrue(dicom.IsDicom);
				ClaimSendPicture mount=Read(0,_imagesDb.Mount.MountNum);
				AssertSamePicture(bytesMount,ToPng(mount.Bitmap!),"The mount");
				Assert.AreEqual(0,mount.ListUnreadable.Count);
				ClaimSendPicture pdf=Read(documentPdf.DocNum);
				CollectionAssert.AreEqual(bytesPdf,pdf.PdfBytes);
				Assert.IsNull(pdf.Bitmap);
				(Document? document,ImageAdjustSettings? imageAdjustSettings)=ClaimAttachPictureReads.FindDocumentOfFile(_imagesDb.Anna.PatNum,CLAIM_NUM,@"C:\Copies\xray12.DCM");
				Assert.AreEqual(documentDicom.DocNum,document?.DocNum);
				using Bitmap bitmapFile=ClaimAttachDicom.Render(document,ClaimAttachDicom.ReadFile(Path.Combine(folder,"Xray12.dcm")),imageAdjustSettings);
				AssertSamePicture(bytesFile,ToPng(bitmapFile),"A file of the patient's");
				Assert.IsNull(ClaimAttachPictureReads.FindDocumentOfFile(_imagesDb.Anna.PatNum,CLAIM_NUM,"Other.dcm").document);
				foreach((long docNum,long mountNum,string text) in new[] { (_imagesDb.Text.DocNum,0L,"The selected file type is invalid."),(_imagesDb.Missing.DocNum,0L,"The file of this image cannot be found."),
					(documentDamaged.DocNum,0L,"The DICOM image could not be read"),(999999L,0L,"This image was deleted on another computer."),(0L,999999L,"Mount was previously deleted.") })
				{
					StringAssert.StartsWith(Assert.ThrowsExactly<ODException>(() => Read(docNum,mountNum),text).Message,text);
				}
				DataCore.NonQ("UPDATE document SET MountItemNum="+POut.Long(_imagesDb.MountItems[1].MountItemNum)+" WHERE DocNum="+POut.Long(documentDamaged.DocNum));
				DataCore.NonQ("DELETE FROM document WHERE DocNum="+POut.Long(_imagesDb.Second.DocNum));
				ClaimSendPicture mountDamaged=Read(0,_imagesDb.Mount.MountNum);
				Assert.AreEqual(documentDamaged.DocNum,mountDamaged.ListUnreadable.Single().DocNum);
				foreach(ClaimSendPicture claimSendPicture in new[] { photo,dicom,mount,mountDamaged }) {
					claimSendPicture.Bitmap!.Dispose();
				}
			}
		}

		///<summary>The pictures of a procedure have no claim yet: whoever may only see the Chart is asked for as one who attaches to a procedure. A server that doesn't know the word is asked as for a claim.</summary>
		[TestMethod]
		public void PicturesOfAProcedure_AreAskedForByTheirOwnWord_WhereTheServerHasIt() {
			using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true);
			try {
				List<string> listAsked=new List<string>();
				List<string> listRows=new List<string>();
				foreach((bool isServed,long claimNum) in new[] { (false,0L),(true,0L),(true,CLAIM_NUM) }) {
					ClaimAttachPictureReads.FuncIsForProcedureServedOverride=() => isServed;
					attachRig.TakeRequests();
					listRows.Add(string.Join(",",ClaimAttachPictureReads.GetRows(_imagesDb.Anna.PatNum,claimNum).Select(x => x.Document.DocNum)));
					Assert.IsNotNull(ClaimAttachPictureReads.Read(_imagesDb.Anna.PatNum,claimNum,_imagesDb.Photo.DocNum).FileBytes);
					listAsked.Add(string.Join(",",attachRig.TakeRequests().Where(x => x.Contains("For=")).Select(x => Uri.UnescapeDataString(x)).Select(x => x.Contains("For=Procedure") ? "Procedure" : x.Contains("ClaimNum="+CLAIM_NUM) ? "the claim" : "Claim").Distinct()));
				}
				CollectionAssert.AreEqual(new[] { "Claim","Procedure","the claim" },listAsked);
				Assert.AreEqual(1,listRows.Distinct().Count());
				Assert.AreNotEqual("",listRows[0]);
			}
			finally {
				ClaimAttachPictureReads.FuncIsForProcedureServedOverride=null;
			}
		}
		#endregion The picker for DentalXChange

		#region The files
		[TestMethod]
		public void AFileIsGiven_WithItsOwnEnding_AndOnlyAPlainNameIsTaken() {
			using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true);
			byte[] bytes=new byte[] { 1,2,3 };
			Assert.AreEqual("Out/20260506_1.jpg",ClaimAttachStore.Give(CLAIM_NUM,"Scan 1.dcm",".jpg",bytes,Guid.NewGuid()));
			Assert.AreEqual("Scan 1.jpg",(string?)attachRig.ListGiven[0].record["DisplayedFileName"]);
			CollectionAssert.AreEqual(bytes,attachRig.ListGiven[0].file);
			foreach(string name in new[] { "../evil.jpg","Out/../../evil.jpg","C:/evil.jpg","" }) {
				attachRig.NameAnswered=name=="" ? " " : name;
				Assert.ThrowsExactly<ApiException>(() => ClaimAttachStore.Give(CLAIM_NUM,"Scan.jpg",".jpg",bytes,Guid.NewGuid()),name);
			}
			Assert.AreEqual("attachment.pdf",ClaimAttachStore.MakeName(" ",".pdf"));
			Assert.AreEqual(255,ClaimAttachStore.MakeName(new string('n',300)+".pdf",".pdf").Length);
		}

		///<summary>A claim's attachments have new numbers after each save.</summary>
		[TestMethod]
		public void AnAttachment_IsFoundAgain_AfterTheClaimWasSaved() {
			using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true);
			attachRig.DictFiles[12]=new byte[] { 7,8 };
			attachRig.DictFiles[13]=Array.Empty<byte>();
			int countReads=0;
			Claim? GetClaim(long claimNum) {
				countReads++;
				return new Claim { ClaimNum=claimNum,Attachments=new List<ClaimAttach> { new ClaimAttach { ClaimAttachNum=11,ActualFileName="Out/a.png" },new ClaimAttach { ClaimAttachNum=12,ActualFileName="Out/b.png" } } };
			}
			string? Copy(long claimAttachNum,string name) => ClaimAttachStore.MakeCopy(CLAIM_NUM,new ClaimAttach { ClaimAttachNum=claimAttachNum,ActualFileName=name },GetClaim);
			foreach((long claimAttachNum,int reads) in new[] { (12L,0),(5L,1),(0L,1) }) {
				countReads=0;
				string path=Copy(claimAttachNum,"Out/b.png")!;
				try {
					Assert.AreEqual(".png",Path.GetExtension(path));
					CollectionAssert.AreEqual(new byte[] { 7,8 },File.ReadAllBytes(path));
				}
				finally {
					File.Delete(path);
				}
				Assert.AreEqual(reads,countReads,"Number "+claimAttachNum);
			}
			Assert.IsNull(Copy(13,"Out/c.png"),"The file is missing.");
			Assert.IsNull(Copy(5,"Out/gone.png"),"The claim has it no more.");
		}
		#endregion The files
	}
}
