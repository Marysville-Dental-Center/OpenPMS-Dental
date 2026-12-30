// READS-SETUP (docs/port-notes/READS-SETUP.md, section 14): the files of an e-mail's attachments through the OpenPMS API: uploadEmailAttach gives it a file and answers with the name under which messages and
// templates keep it, getEmailAttachFile answers with the file. This computer opens no folder of the practice for them and has copies only, in the program's temporary folder, which is emptied when the program
// closes. Off in this build, where the attachments folder is used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.FileIO;
using DbEmailAttach=OpenPmsDentalBusiness.EmailAttach;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>What asks the server waits for it, on a window's thread behind a progress window (PracticeFiles.Wait). Throws ApiException.</summary>
	public static class EmailAttachStore {
		private const string FOLDER="EmailAttachments";

		//FALLBACK until uploadEmailAttach and getEmailAttachFile are in the generated client: the operations written by hand.
		public static ApiOperation UploadEmailAttach { get; }=new ApiOperation("uploadEmailAttach","POST","/emailattaches/Files","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
			permission:"EmailSend",typeRequest:null,typeResponse:typeof(EmailAttachFileStored));
		public static ApiOperation GetEmailAttachFile { get; }=new ApiOperation("getEmailAttachFile","GET","/emailattaches/{EmailAttachNum}/File","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
			permission:"EmailSend,ChartModule",typeRequest:null,typeResponse:null);

		///<summary>Claims keep their attachments in the same folder, so both go together. Images in a cloud store: the windows still write there themselves.</summary>
		public static bool IsOn => MailboxReads.IsOn() && ClaimAttachStore.IsOn && !CloudStorage.IsCloudStorage;

		///<summary>In place of the attachments folder: where a window writes the file that it composes, and where the copies are.</summary>
		public static string GetFolder() {
			string folder=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),FOLDER);
			Directory.CreateDirectory(folder);
			return folder;
		}

		///<summary>Gives the API a file for an outgoing e-mail. Returns EmailAttach.ActualFileName. A file that no message names in the end is taken away by the API after some days. fileKey: the same for the same
		///file, so that sending it again after an answer that never came makes no second one.</summary>
		public static string Give(EmailApiClient emailApiClient,string displayedFileName,byte[] arrayFile,Guid fileKey) {
			string actualFileName="";
			PracticeFiles.Wait(() => actualFileName=emailApiClient.UploadAttach(displayedFileName,arrayFile,fileKey).ActualFileName);
			actualFileName=ApiEmail.ToProgramFileName(ApiEmail.CheckAllocatedName(actualFileName));
			string path=ODFileUtils.CombinePaths(GetFolder(),actualFileName);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path,arrayFile);//to be looked at before the message is stored: until then the API has no number for it
			return actualFileName;
		}

		///<summary>For a file that a window wrote under a name of its own, which it has once: the same key when the user sends the message again.</summary>
		public static Guid MakeFileKey(string fileNameOfWindow,byte[] arrayFile) {
			byte[] arrayHash=SHA256.HashData(Encoding.UTF8.GetBytes(fileNameOfWindow+"\n"+Convert.ToHexString(SHA256.HashData(arrayFile))));
			return new Guid(arrayHash.AsSpan(0,16));
		}

		///<summary>For a new message with the files of another one, whose numbers it doesn't have: under which number the API finds the file. Call before the number is taken off.</summary>
		public static void NoteSource(DbEmailAttach emailAttach) {
			emailAttach.TagOD=emailAttach.EmailAttachNum;
		}

		///<summary>The path of a copy on this computer. When the store doesn't have the file: a path at which there is none, as in the folder. Null as StoredFiles.TryGetAttachPath.</summary>
		public static string? TryGetPath(DbEmailAttach emailAttach) {
			long emailAttachNum=emailAttach.EmailAttachNum!=0 ? emailAttach.EmailAttachNum : emailAttach.TagOD is long numSource ? numSource : 0;
			string? path=StoredFiles.TryGetAttachPath(emailAttach.ActualFileName,"EmailAttachNum "+emailAttachNum.ToString());
			if(path==null || emailAttachNum==0 || File.Exists(path)) {//a stored file's name is given once, so a copy is never an old one
				return path;
			}
			PracticeFiles.Wait(() => MakeCopy(emailAttachNum,path));
			return path;
		}

		///<summary>Whole, or not at all.</summary>
		private static void MakeCopy(long emailAttachNum,string path) {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			string pathPart=path+".part";
			try {
				using(FileStream fileStream=new FileStream(pathPart,FileMode.Create,FileAccess.ReadWrite,FileShare.None,81920)) {
					ApiEmail.GetClient().GetAttachFile(emailAttachNum,fileStream);
				}
				File.Move(pathPart,path,overwrite:true);
			}
			catch(ApiException ex) when(ex.Status==404) {
				ApiLog.Write("READS-SETUP: the file of EmailAttachNum "+emailAttachNum.ToString()+" is not there: "+ex.ToLogLine());
			}
			finally {
				File.Delete(pathPart);//nothing when it was moved
			}
		}
	}
}
