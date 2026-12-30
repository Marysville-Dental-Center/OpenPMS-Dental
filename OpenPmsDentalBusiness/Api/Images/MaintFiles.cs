// READS-SETUP (docs/port-notes/READS-SETUP.md, section 14): the files of maintenance through the OpenPMS API: the picture of a checklist's step and a file that is a result. This computer opens no folder of the
// practice for them. Off in this build, where the images folder is used (MaintAttachments).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>Each waits for the server, on a window's thread behind a progress window (PracticeFiles.Wait). Throws ApiException.</summary>
	public static class MaintFiles {
		private const string MediaFile="application/octet-stream";
		private static readonly TimeSpan _timeoutFile=TimeSpan.FromMinutes(10);

		public static bool IsOn => ApiRouting.IsReadInThisBuild(ApiArea.Maintenance);

		///<summary>For an item that is stored. fileName: as the step or the completion has it. The same name with the same content is stored already, so this can be done again.</summary>
		public static void Give(long maintItemNum,bool isStepPicture,string fileName,byte[] arrayFile) {
			ApiOperation apiOperation=ApiOperations.UploadMaintFile;
			if(arrayFile.Length==0) {
				throw ImagesCalls.MakeRefused(apiOperation,422,"empty_file",Lans.g("ImagesCalls","The file is empty."));
			}
			JsonObject about=new JsonObject { ["Use"]=isStepPicture ? "StepPicture" : "Result",["FileName"]=fileName,["Sha256"]=PracticeFiles.GetSha256(arrayFile) };
			PracticeFiles.Wait(() => SetupListCalls.GetSession().SendMultipart<PracticeFile>(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path("MaintItemNum",maintItemNum),Body=about,
				MultipartJsonName="About",Timeout=_timeoutFile,FilePart=new ApiFilePart("File",MediaFile,() => new MemoryStream(arrayFile,writable:false),arrayFile.Length,long.MaxValue) },new[] { MediaFile }));
		}

		///<summary>Null when the step has none, or it isn't in the store. One that is larger than a picture may be ends in IOException.</summary>
		public static byte[]? GetStepPicture(long maintStepNum) {
			using MemoryStream memoryStream=new MemoryStream();
			return TryGet(ApiOperations.GetMaintStepPicture,"MaintStepNum",maintStepNum,memoryStream,MaintAttachments.PICTURE_BYTES_MAX) ? memoryStream.ToArray() : null;
		}

		///<summary>A copy of a completion's file on this computer, in the program's temporary folder. Null when it isn't in the store.</summary>
		public static string? MakeCopy(long maintRecordValueNum,string fileName) {
			string path=PrefC.GetRandomTempFile(Path.GetExtension(fileName));
			bool isWhole=false;
			try {
				using(FileStream fileStream=new FileStream(path,FileMode.Create,FileAccess.ReadWrite,FileShare.None,81920)) {
					isWhole=TryGet(ApiOperations.GetMaintRecordValueFile,"MaintRecordValueNum",maintRecordValueNum,fileStream,long.MaxValue);
				}
				return isWhole ? path : null;
			}
			finally {
				if(!isWhole) {
					File.Delete(path);
				}
			}
		}

		private static bool TryGet(ApiOperation apiOperation,string pathName,long key,Stream stream,long lengthMax) {
			if(key==0) {
				return false;
			}
			try {
				PracticeFiles.Wait(() => SetupListCalls.GetSession().SendForFile(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path(pathName,key),Timeout=_timeoutFile },stream,lengthMax));
				return true;
			}
			catch(ApiException ex) when(ex.Status==404) {
				ApiLog.Write("READS-SETUP: the file of "+pathName+" "+key.ToString()+" is not there: "+ex.ToLogLine());
				return false;
			}
		}
	}
}
