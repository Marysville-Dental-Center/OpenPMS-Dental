// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): the files of a claim's attachments through the OpenPMS API: uploadClaimAttach gives it a file and answers with the name under which the claim keeps it,
// getClaimAttachFile answers with the file. The program opens no path of the server for them. Off in this build, where the attachments folder is used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimAttach=OpenPmsDentalBusiness.ClaimAttach;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>All of it waits for the answer, so it is for background threads and progress windows. Throws ApiException.</summary>
	public static class ClaimAttachStore {
		private const int LENGTH_NAME_MAX=255;
		private static readonly TimeSpan _timeoutFile=TimeSpan.FromMinutes(10);

		public static bool IsOn => ClaimReads.IsOn();

		///<summary>Gives the API a file for the claim. The answer is ClaimAttach.ActualFileName. A file that no claim names in the end is taken away by the API after some days. extension: the file's, which
		///can be another than that of the name that shows. fileKey: made once for this file, so that sending it again after an answer that never came makes no second one.</summary>
		public static string Give(long claimNum,string displayedFileName,string extension,byte[] arrayFile,Guid fileKey) {
			JsonObject record=new JsonObject { ["ClaimNum"]=claimNum,["DisplayedFileName"]=MakeName(displayedFileName,extension) };
			string actualFileName=ImagesCalls.SendFile<EmailAttachFileStored>(ApiOperations.UploadClaimAttach,"Attach",record,arrayFile,fileKey).Value!.ActualFileName;
			if(!StoredFiles.IsAttachName(actualFileName)) {
				throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.UploadClaimAttach.OperationId,nameof(EmailAttachFileStored.ActualFileName));
			}
			return actualFileName;
		}

		///<summary>The API takes the ending of the stored file from it.</summary>
		public static string MakeName(string? displayedFileName,string extension) {
			string stem=Path.GetFileNameWithoutExtension(displayedFileName??"").Trim();
			if(stem=="") {
				stem="attachment";
			}
			int lengthStem=LENGTH_NAME_MAX-extension.Length;
			return (stem.Length>lengthStem ? stem.Substring(0,lengthStem) : stem)+extension;
		}

		///<summary>A copy of an attachment's file on this computer, in the program's temporary folder. Null when there is none. A claim's attachments get new numbers when it is saved: one that is not found under
		///its number is looked for by its stored name on the claim as it is now. funcGetClaim: for a test.</summary>
		public static string? MakeCopy(long claimNum,DbClaimAttach claimAttach,Func<long,DbClaim?>? funcGetClaim=null) {
			long claimAttachNum=claimAttach.ClaimAttachNum;
			for(int i=0;i<2;i++) {
				if(claimAttachNum>0) {
					string path=PrefC.GetRandomTempFile(ImageFiles.GetExtension(claimAttach.ActualFileName));
					try {
						CopyTo(ApiOperations.GetClaimAttachFile,nameof(DbClaimAttach.ClaimAttachNum),claimAttachNum,path);
						return path;
					}
					catch(ApiException ex) when(ex.Status==404) {
						if(ex.Code=="file_missing") {
							return null;
						}
					}
				}
				if(i==0) {
					DbClaim? claim=funcGetClaim==null ? ClaimReads.Read(claimNum)?.Claim : funcGetClaim(claimNum);
					claimAttachNum=claim?.Attachments?.FirstOrDefault(x => x.ActualFileName==claimAttach.ActualFileName)?.ClaimAttachNum??0;
				}
			}
			return null;
		}

		///<summary>Whole, or not at all.</summary>
		private static void CopyTo(ApiOperation apiOperation,string pathName,long key,string path) {
			bool isWhole=false;
			try {
				using(FileStream fileStream=new FileStream(path,FileMode.Create,FileAccess.ReadWrite,FileShare.None,81920)) {
					SetupListCalls.GetSession().SendForFile(MakeCall(apiOperation,pathName,key),fileStream,long.MaxValue);
				}
				isWhole=true;
			}
			finally {
				if(!isWhole) {
					File.Delete(path);
				}
			}
		}

		private static ApiCall MakeCall(ApiOperation apiOperation,string pathName,long key) {
			return new ApiCall(apiOperation) { PathValues=SetupListCalls.Path(pathName,key),Timeout=_timeoutFile };
		}

		///<summary>getEobFile: an EOB scan's bytes; null when there is none. A file larger than lengthMax ends in IOException.</summary>
		public static byte[]? ReadEobFile(long eobAttachNum,long lengthMax) {
			using MemoryStream memoryStream=new MemoryStream();
			try {
				SetupListCalls.GetSession().SendForFile(MakeCall(ApiOperations.GetEobFile,"EobAttachNum",eobAttachNum),memoryStream,lengthMax);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
			return memoryStream.ToArray();
		}
	}
}
