// READS-FILES (docs/specs/api-practice-files.md): the practice's own files through the OpenPMS API: pictures of sheets and e-mails, backgrounds of claim forms, letter templates and blank
// forms. What came is kept in memory; a later use asks whether it changed. While the server doesn't serve the practice's files the program opens its shared folder itself, as without the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>The specification's PracticeFolder, by the same names. Nothing of the program asks for Wiki any more (docs/specs/wiki-removal.md).</summary>
	public enum PracticeFolder {
		SheetImages,
		ClaimForms,
		EmailImages,
		Wiki,
		LetterTemplates,
		Forms,
	}

	///<summary>What the server answered about one file, kept in memory. Bytes: null when it isn't in the store.</summary>
	public sealed class StoredPracticeFile {
		public byte[]? Bytes { get; }
		internal string ETag { get; }
		///<summary>When the server last said that this is the file.</summary>
		internal DateTimeOffset DateTimeAsked { get; set; }

		internal StoredPracticeFile(byte[]? arrayBytes,string eTag,DateTimeOffset dateTimeAsked) {
			Bytes=arrayBytes;
			ETag=eTag;
			DateTimeAsked=dateTimeAsked;
		}

		///<summary>As new Bitmap(path) opens a file. Null when it isn't there or is no picture. The caller disposes it.</summary>
		public Bitmap? OpenBitmap() {
			return Open(stream => new Bitmap(stream));
		}

		///<summary>As Image.FromFile opens a file: a metafile stays one. Null when it isn't there or is no picture. The caller disposes it.</summary>
		public Image? OpenImage() {
			return Open(stream => Image.FromStream(stream));
		}

		private T? Open<T>(Func<Stream,T> func) where T:Image {
			if(Bytes==null || Bytes.Length==0) {
				return null;
			}
			try {
				return func(new MemoryStream(Bytes,writable:false));//the picture reads it as long as it lives; it holds nothing to dispose
			}
			catch(ArgumentException) {//no picture
				return null;
			}
			catch(System.Runtime.InteropServices.ExternalException) {//a damaged one
				return null;
			}
		}
	}

	///<summary>Every call throws ApiException for a refusal that a person has to read. "Null" says: the program opens its own folder.</summary>
	public static class PracticeFiles {
		private const string LAN="PracticeFiles";
		public const string CodeMissing="file_missing";
		public const string CodeNameInUse="name_in_use";
		public const string CodeChanged="file_changed";
		private const string CODE_NOT_THIS_TYPE="not_this_type";
		///<summary>The server doesn't serve these files, or not of this folder (a letter template's outside the store): the program goes on as without the API.</summary>
		private static readonly string[] _arrayCodesNotServed={ "files_not_accepted","store_not_folder","folder_not_served" };
		private const string MediaFile="application/octet-stream";
		private static readonly TimeSpan _timeoutFile=TimeSpan.FromMinutes(1);
		///<summary>An answer this young is not asked for again: a window calculates its sheet at every change, and a batch prints the same picture hundreds of times.</summary>
		private static readonly TimeSpan _ageFresh=TimeSpan.FromMinutes(1);
		///<summary>What is kept at most; the files asked for longest ago go first.</summary>
		private const long BYTES_KEPT_MAX=64*1024*1024;
		private const long BYTES_FILE_MAX=256*1024*1024;

		private sealed class Kept {
			public readonly Dictionary<(PracticeFolder folder,string name,long clinicNum),StoredPracticeFile> Files
				=new Dictionary<(PracticeFolder folder,string name,long clinicNum),StoredPracticeFile>();
			public readonly Dictionary<PracticeFolder,DateTimeOffset> NotServed=new Dictionary<PracticeFolder,DateTimeOffset>();
		}

		///<summary>By session: another user or another server starts with nothing.</summary>
		private static readonly ConditionalWeakTable<ApiSession,Kept> _conditionalWeakTableKept=new ConditionalWeakTable<ApiSession,Kept>();

		public static TimeProvider TimeProviderCur { get; set; }=TimeProvider.System;
		///<summary>Runs a call that asks the server: given by the program, which shows that it waits when it is on a window's thread. Null: the call runs where it is.</summary>
		public static Action<Action>? ActionWait { get; set; }

		///<summary>Whether the server is asked first. Sends nothing.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Images);
		}

		///<summary>As IsOn, until the server says that it doesn't serve the files of this folder. Sends nothing.</summary>
		public static bool IsServed(PracticeFolder practiceFolder) {
			if(!IsOn()) {
				return false;
			}
			Kept kept;
			try {
				kept=_conditionalWeakTableKept.GetValue(SetupListCalls.GetSession(),x => new Kept());
			}
			catch(ApiException) {//nobody is signed in there, or it doesn't answer: the call that needs a file says so
				return true;
			}
			lock(kept) {
				return !IsNotServed(kept,practiceFolder);
			}
		}

		#region Files
		///<summary>Asks for the files that weren't asked for in the last minute, so that drawing needs nobody. False: the program opens its own folder.</summary>
		public static bool Load(PracticeFolder practiceFolder,IEnumerable<string?> enumerableNames,long clinicNum=0) {
			if(!IsOn()) {
				return false;
			}
			ApiSession apiSession=SetupListCalls.GetSession();
			Kept kept=_conditionalWeakTableKept.GetValue(apiSession,x => new Kept());
			List<string> listNames=enumerableNames.Where(x => !string.IsNullOrEmpty(x)).Select(x => x!.Replace('\\','/')).Distinct(StringComparer.Ordinal).ToList();
			lock(kept) {
				if(IsNotServed(kept,practiceFolder)) {
					return false;
				}
				listNames.RemoveAll(x => kept.Files.TryGetValue((practiceFolder,x,clinicNum),out StoredPracticeFile? storedPracticeFile) && IsFresh(storedPracticeFile.DateTimeAsked));
			}
			if(listNames.Count==0) {
				return true;
			}
			bool isServed=true;
			Wait(() => {
				foreach(string name in listNames) {
					isServed=isServed && Ask(apiSession,kept,practiceFolder,name,clinicNum);
				}
			});
			return isServed;
		}

		///<summary>The file as it was last loaded, without asking whether it changed; one that wasn't loaded yet is asked for. Null: the program opens its own folder.</summary>
		public static StoredPracticeFile? Find(PracticeFolder practiceFolder,string? name,long clinicNum=0) {
			if(!IsOn()) {
				return null;
			}
			if(string.IsNullOrEmpty(name)) {
				return new StoredPracticeFile(null,"",TimeProviderCur.GetUtcNow());
			}
			name=name.Replace('\\','/');
			StoredPracticeFile? storedPracticeFile=FindKept(practiceFolder,name,clinicNum);
			if(storedPracticeFile==null && Load(practiceFolder,new[] { name },clinicNum)) {
				storedPracticeFile=FindKept(practiceFolder,name,clinicNum);
			}
			return storedPracticeFile;
		}

		///<summary>The file as it is now, but for a change of the last minute. Null as Find.</summary>
		public static StoredPracticeFile? Get(PracticeFolder practiceFolder,string? name,long clinicNum=0) {
			return Load(practiceFolder,new[] { name },clinicNum) ? Find(practiceFolder,name,clinicNum) : null;
		}

		private static StoredPracticeFile? FindKept(PracticeFolder practiceFolder,string name,long clinicNum) {
			Kept kept=_conditionalWeakTableKept.GetValue(SetupListCalls.GetSession(),x => new Kept());
			lock(kept) {
				return kept.Files.TryGetValue((practiceFolder,name,clinicNum),out StoredPracticeFile? storedPracticeFile) ? storedPracticeFile : null;
			}
		}

		///<summary>False: not served.</summary>
		private static bool Ask(ApiSession apiSession,Kept kept,PracticeFolder practiceFolder,string name,long clinicNum) {
			(PracticeFolder,string,long) key=(practiceFolder,name,clinicNum);
			StoredPracticeFile? storedPracticeFileKept;
			lock(kept) {
				kept.Files.TryGetValue(key,out storedPracticeFileKept);
			}
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("Folder",practiceFolder.ToString()),
				new KeyValuePair<string,string>("Name",name) };
			if(clinicNum>0) {
				listQuery.Add(new KeyValuePair<string,string>("ClinicNum",clinicNum.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			}
			StoredPracticeFile storedPracticeFile;
			try {
				using MemoryStream memoryStream=new MemoryStream();
				ApiFileAnswer apiFileAnswer=apiSession.SendForFile(new ApiCall(ApiOperations.GetPracticeFile) { Query=listQuery,Timeout=_timeoutFile,
					IfNoneMatch=string.IsNullOrEmpty(storedPracticeFileKept?.ETag) ? null : storedPracticeFileKept!.ETag },memoryStream,BYTES_FILE_MAX);
				storedPracticeFile=apiFileAnswer.IsUnchanged ? storedPracticeFileKept! : new StoredPracticeFile(memoryStream.ToArray(),apiFileAnswer.ETag,TimeProviderCur.GetUtcNow());
			}
			catch(ApiException ex) when(IsNotServed(ex)) {
				KeepNotServed(kept,practiceFolder,ex);
				return false;
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code==CodeMissing) {
				storedPracticeFile=new StoredPracticeFile(null,"",TimeProviderCur.GetUtcNow());
			}
			catch(ApiUnavailableException ex) when(storedPracticeFileKept?.Bytes!=null) {//as it was a while ago is better than no print
				ApiLog.Write("READS-FILES: a file of "+practiceFolder+" is used as it was read before: "+ex.ToLogLine());
				return true;
			}
			Keep(kept,key,storedPracticeFile);
			return true;
		}

		private static void Keep(Kept kept,(PracticeFolder,string,long) key,StoredPracticeFile storedPracticeFile) {
			lock(kept) {
				storedPracticeFile.DateTimeAsked=TimeProviderCur.GetUtcNow();
				kept.Files[key]=storedPracticeFile;
				long bytesKept=kept.Files.Values.Sum(x => (long)(x.Bytes?.Length??0));
				foreach(KeyValuePair<(PracticeFolder,string,long),StoredPracticeFile> keyValuePair in kept.Files.OrderBy(x => x.Value.DateTimeAsked).ToList()) {
					if(bytesKept<=BYTES_KEPT_MAX || keyValuePair.Value==storedPracticeFile) {
						break;
					}
					bytesKept-=keyValuePair.Value.Bytes?.Length??0;
					kept.Files.Remove(keyValuePair.Key);
				}
			}
		}
		#endregion Files

		#region Names and new files
		///<summary>The files somebody can choose from, by name. Null: the program lists its own folder.</summary>
		public static List<string>? GetNames(PracticeFolder practiceFolder) {
			if(!IsOn()) {
				return null;
			}
			ApiSession apiSession=SetupListCalls.GetSession();
			Kept kept=_conditionalWeakTableKept.GetValue(apiSession,x => new Kept());
			lock(kept) {
				if(IsNotServed(kept,practiceFolder)) {
					return null;
				}
			}
			List<string>? listNames=null;
			Wait(() => {
				try {
					listNames=apiSession.Send<PracticeFileList>(new ApiCall(ApiOperations.ListPracticeFiles) {
						Query=new[] { new KeyValuePair<string,string>("Folder",practiceFolder.ToString()) } }).Value!.Items.Select(x => x.Name).OrderBy(x => x,StringComparer.OrdinalIgnoreCase).ToList();
				}
				catch(ApiException ex) when(IsNotServed(ex)) {
					KeepNotServed(kept,practiceFolder,ex);
				}
			});
			return listNames;
		}

		///<summary>Puts a file into its folder. The same name with the same content is done already; with another content it is refused (IsNameInUse). sha256Replaced: of the letter template that this
		///one was made from; when that isn't the stored one any more, it is refused (CodeChanged).</summary>
		public static void Upload(PracticeFolder practiceFolder,string name,byte[] arrayBytes,string sha256Replaced="") {
			ApiOperation apiOperation=ApiOperations.UploadPracticeFile;
			if(arrayBytes.Length==0) {
				throw ImagesCalls.MakeRefused(apiOperation,422,"empty_file",Lans.g("ImagesCalls","The file is empty."));
			}
			name=name.Replace('\\','/');
			ApiSession apiSession=SetupListCalls.GetSession();
			JsonObject about=new JsonObject { ["Folder"]=practiceFolder.ToString(),["Name"]=name,["Sha256"]=GetSha256(arrayBytes) };
			if(sha256Replaced!="") {
				about["Replaces"]=sha256Replaced;
			}
			Wait(() => {
				long lengthMax=ImagesCalls.GetMaxFileBytes(apiSession);
				if(arrayBytes.Length>lengthMax) {
					throw ImagesCalls.MakeTooLarge(apiOperation,lengthMax/1024/1024);
				}
				try {
					apiSession.SendMultipart<PracticeFile>(new ApiCall(apiOperation) { Body=about,MultipartJsonName="About",Timeout=_timeoutFile,
						FilePart=new ApiFilePart("File",MediaFile,() => new MemoryStream(arrayBytes,writable:false),arrayBytes.Length,lengthMax) },new[] { MediaFile });
				}
				catch(ApiException ex) when(ex.Status==413 || ex.Code==ImagesCalls.CodeFileTooLarge) {
					throw ImagesCalls.MakeTooLarge(apiOperation,ex.MaxFileMegabytes,ex);
				}
				catch(ApiException ex) when(ex.Code==CODE_NOT_THIS_TYPE) {
					throw ImagesCalls.MakeRefused(apiOperation,422,CODE_NOT_THIS_TYPE,practiceFolder==PracticeFolder.LetterTemplates
						? Lans.g(LAN,"A letter template is a file of a word processor: .docx, .docm, .dotx, .dotm, .doc, .dot, .rtf or .odt.")
						: Lans.g(LAN,"This file is not a picture that Open PMS can show."),ex);
				}
				catch(ApiException ex) when(ex.Code==CodeNameInUse) {
					throw ImagesCalls.MakeRefused(apiOperation,409,CodeNameInUse,Lans.g(LAN,"There is another file of this name already. Please give this one another name."),ex);
				}
				catch(ApiException ex) when(ex.Code==CodeChanged) {
					throw ImagesCalls.MakeRefused(apiOperation,409,CodeChanged,Lans.g(LAN,"Somebody else changed this file in the meantime. Nothing was overwritten."),ex);
				}
			});
			Kept kept=_conditionalWeakTableKept.GetValue(apiSession,x => new Kept());
			Keep(kept,(practiceFolder,name,0),new StoredPracticeFile(arrayBytes,"",TimeProviderCur.GetUtcNow()));
		}

		public static bool IsNameInUse(ApiException apiException) {
			return apiException.Code==CodeNameInUse;
		}

		public static string GetSha256(byte[] arrayBytes) {
			return Convert.ToHexString(SHA256.HashData(arrayBytes)).ToLowerInvariant();
		}
		#endregion Names and new files

		internal static void Wait(Action action) {
			if(ActionWait==null) {
				action();
				return;
			}
			ActionWait(action);
		}

		///<summary>The next call for the folder asks the server again: what it serves may have changed.</summary>
		internal static void ForgetNotServed(PracticeFolder practiceFolder) {
			Kept kept=_conditionalWeakTableKept.GetValue(SetupListCalls.GetSession(),x => new Kept());
			lock(kept) {
				kept.NotServed.Remove(practiceFolder);
			}
		}

		private static bool IsFresh(DateTimeOffset dateTimeOffset) {
			return TimeProviderCur.GetUtcNow()-dateTimeOffset<_ageFresh;
		}

		private static bool IsNotServed(ApiException apiException) {
			return apiException.Status==409 && _arrayCodesNotServed.Contains(apiException.Code);
		}

		private static bool IsNotServed(Kept kept,PracticeFolder practiceFolder) {
			return kept.NotServed.TryGetValue(practiceFolder,out DateTimeOffset dateTimeOffset) && IsFresh(dateTimeOffset);
		}

		private static void KeepNotServed(Kept kept,PracticeFolder practiceFolder,ApiException apiException) {
			ApiLog.Write("READS-FILES: the program opens the files of "+practiceFolder+" itself: "+apiException.ToLogLine());
			lock(kept) {
				kept.NotServed[practiceFolder]=TimeProviderCur.GetUtcNow();
			}
		}
	}
}
