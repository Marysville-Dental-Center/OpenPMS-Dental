// CLAIMS-MOVE-6 follow-up (docs/specs/claims-move-program.md, section 8, G18 and G26): the medical EOB prompt (MedicalEobL.PromptToAttachMedicalEob)
// with the claims area served by the OpenPMS API. receiveEraClaim and createClaimsFromProcedures with Step Others ask it themselves, as 409
// questions medical_eob.{ClaimNum} (attach the medical EOB to this primary dental claim?) and medical_eob_files.{ClaimNum} (attach the medical claim
// payment's EOB files? No picks a file instead), and attach the payment's EOB files in the API. Only the file picker is the program's: a file
// picked is copied into the claim attachment folder by the program, as ClaimAttaches.AttachFileToClaim copies it, and its row made through
// createClaimAttach after the write. Edit Claim's own prompt at OK attaches through createClaimAttach the same way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using ClaimAttachStore=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimAttachStore;

namespace OpenPmsDentalBusiness {
	///<summary>The question loop's asker for one request that may ask the medical EOB questions: the two codes asked as MedicalEobL asks them (the
	///program's words come in the question's text), every other question passed on. A file to pick (No to the files question, or Yes to the claim
	///with no files question after it) is picked through the program's picker and kept; after the request succeeded, Finish picks for a Yes still
	///waiting and AttachPicked attaches the files. A request cancelled or refused drops them: nothing is attached.</summary>
	public sealed class MedicalEobAsking {
		private readonly Func<ApiQuestion,string?> _funcAskOther;
		private readonly Func<string,bool> _funcAskYesNo;
		private readonly Func<bool> _funcIsAtoZUsed;
		private readonly Action _actionShowNoAtoZ;
		private readonly Func<string?> _funcPickFile;
		///<summary>The claim whose medical_eob question was answered Yes while its files question has not come yet (0: none).</summary>
		private long _claimNumYesWaiting;
		///<summary>The program stops asking about the other claims once it found no A to Z folder (MedicalEobL.PromptForOneClaim returns false).
		///</summary>
		private bool _isStopped;
		private readonly List<(long claimNum,string filePath)> _listPicked=new List<(long,string)>();

		///<param name="funcAskOther">The asker of every other question (ClaimsApiQuestionL.Ask).</param>
		///<param name="funcAskYesNo">The program's Yes and No box titled Medical EOB, with the question's text; true for Yes.</param>
		///<param name="funcIsAtoZUsed">Whether the claim attachment folder is the A to Z folder on this computer.</param>
		///<param name="actionShowNoAtoZ">The program's message when it is not.</param>
		///<param name="funcPickFile">The program's file picker (Select the medical EOB); null when staff cancel.</param>
		public MedicalEobAsking(Func<ApiQuestion,string?> funcAskOther,Func<string,bool> funcAskYesNo,Func<bool> funcIsAtoZUsed,Action actionShowNoAtoZ,
			Func<string?> funcPickFile)
		{
			_funcAskOther=funcAskOther;
			_funcAskYesNo=funcAskYesNo;
			_funcIsAtoZUsed=funcIsAtoZUsed;
			_actionShowNoAtoZ=actionShowNoAtoZ;
			_funcPickFile=funcPickFile;
		}

		///<summary>The files picked so far, by the dental claim they go to, in the order picked.</summary>
		public IReadOnlyList<(long claimNum,string filePath)> ListPicked => _listPicked;

		///<summary>The asker to pass to the question loop.</summary>
		public string? Ask(ApiQuestion apiQuestion) {
			long claimNumFiles=ClaimsMedicalEob.GetClaimNum(apiQuestion,ClaimsMedicalEob.CodePrefixMedicalEobFiles);
			if(_claimNumYesWaiting!=0 && claimNumFiles!=_claimNumYesWaiting) {
				//Yes to a claim and no files question after it: the medical claim's payment has no EOB files, so the program picks a file now,
				//before it asks about the next claim.
				PickFile(_claimNumYesWaiting);
			}
			_claimNumYesWaiting=0;
			if(claimNumFiles!=0) {
				if(_funcAskYesNo(apiQuestion.Text)) {
					return GetChoice(apiQuestion,isYes:true);
				}
				PickFile(claimNumFiles);//No: choose a file instead.
				return GetChoice(apiQuestion,isYes:false);
			}
			long claimNum=ClaimsMedicalEob.GetClaimNum(apiQuestion,ClaimsMedicalEob.CodePrefixMedicalEob);
			if(claimNum==0) {
				return _funcAskOther(apiQuestion);
			}
			if(_isStopped || !_funcAskYesNo(apiQuestion.Text)) {
				return GetChoice(apiQuestion,isYes:false);
			}
			if(!_funcIsAtoZUsed()) {
				_actionShowNoAtoZ();
				_isStopped=true;
				return GetChoice(apiQuestion,isYes:false);//nothing attached to this claim, and the others are not asked about
			}
			_claimNumYesWaiting=claimNum;
			return GetChoice(apiQuestion,isYes:true);
		}

		///<summary>After the request succeeded: a Yes whose files question never came picks its file now (the last claim asked about).</summary>
		public void Finish() {
			if(_claimNumYesWaiting!=0) {
				PickFile(_claimNumYesWaiting);
				_claimNumYesWaiting=0;
			}
		}

		private void PickFile(long claimNum) {
			string? filePath=_funcPickFile();
			if(!string.IsNullOrEmpty(filePath)) {
				_listPicked.Add((claimNum,filePath));
			}
		}

		///<summary>The value of the question's Yes or No; the first or last choice when the API labels them otherwise.</summary>
		private static string? GetChoice(ApiQuestion apiQuestion,bool isYes) {
			string? value=ApiClaims.GetChoiceValue(apiQuestion,isYes ? "Yes" : "No");
			if(value!=null || apiQuestion.Choices.Count==0) {
				return value;
			}
			return isYes ? apiQuestion.Choices[0].value : apiQuestion.Choices[apiQuestion.Choices.Count-1].value;
		}
	}

	public static class ClaimsMedicalEob {
		public const string CodePrefixMedicalEob="medical_eob.";
		public const string CodePrefixMedicalEobFiles="medical_eob_files.";

		///<summary>Tests only: the claim attachment folder instead of EmailAttaches.GetAttachPath (which reads the preferences).</summary>
		public static Func<string>? FuncGetAttachPathOverride { get; set; }

		///<summary>The dental claim a medical EOB question is about (codePrefix and the claim's number), or 0 when it is not that question.</summary>
		public static long GetClaimNum(ApiQuestion apiQuestion,string codePrefix) {
			if(!apiQuestion.Code.StartsWith(codePrefix,StringComparison.Ordinal)) {
				return 0;
			}
			if(long.TryParse(apiQuestion.Code.Substring(codePrefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long claimNum) && claimNum>0) {
				return claimNum;
			}
			return 0;
		}

		///<summary>ClaimAttaches.AttachFileToClaim with the claims area served: the file copied into the claim attachment folder under a new name, as
		///the program copies it, then the claim's attachment row through createClaimAttach with MedicalEob (CLAIMS-MOVE-11, G26): the API puts EoB
		///first in the claim's AttachedFlags, saves the claim and writes the ClaimEdit log "Medical EOB attached to the claim from {date}: {name}", as
		///the program does. Throws ODException with the program's words, or the API's when it refuses (the copied file is removed again then).
		///</summary>
		public static void AttachFileRouted(long claimNum,string sourceFilePath,string displayedFileName) {
			if(ClaimAttachStore.IsOn) {//READS-RD6
				if(string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath)) {
					throw new ODException(Lans.g("ClaimAttaches","File not found:")+" "+sourceFilePath);
				}
				AttachBytesRouted(claimNum,() => File.ReadAllBytes(sourceFilePath),Path.GetExtension(sourceFilePath),
					string.IsNullOrWhiteSpace(displayedFileName) ? Path.GetFileName(sourceFilePath) : displayedFileName);
				return;
			}
			if(FuncGetAttachPathOverride==null && PrefC.AtoZfolderUsed!=DataStorageType.LocalAtoZ) {
				throw new ODException(Lans.g("ClaimAttaches","Claim attachments need the A to Z images folder."));
			}
			if(string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath)) {
				throw new ODException(Lans.g("ClaimAttaches","File not found:")+" "+sourceFilePath);
			}
			string attachPath=FuncGetAttachPathOverride!=null ? FuncGetAttachPathOverride() : EmailAttaches.GetAttachPath();
			string actualFileName=ClaimAttaches.GetNewAttachFileName(Path.GetExtension(sourceFilePath));
			while(File.Exists(ODFileUtils.CombinePaths(attachPath,actualFileName))) {
				actualFileName=ClaimAttaches.GetNewAttachFileName(Path.GetExtension(sourceFilePath));
			}
			string pathCopied=ODFileUtils.CombinePaths(attachPath,actualFileName);
			File.Copy(sourceFilePath,pathCopied);
			try {
				ApiClaims.CreateClaimAttach(claimNum,actualFileName,
					string.IsNullOrWhiteSpace(displayedFileName) ? Path.GetFileName(sourceFilePath) : displayedFileName,isMedicalEob:true);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: createClaimAttach for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				try {
					File.Delete(pathCopied);
				}
				catch(IOException exDelete) {
					ApiLog.Write("CLAIMS-MOVE: the copied attachment "+actualFileName+" could not be removed: "+exDelete.Message);
				}
				throw new ODException(ClaimsAreaRouted.GetPlainText(ex),ex);//NAMES-API: an exception's message is logged: numbers only
			}
		}

		///<summary>ClaimAttaches.AttachMedicalEob with the claims area served: one of the medical claim payment's EOB files (AttachFileRouted).
		///</summary>
		public static void AttachMedicalEobRouted(long claimNumDental,EobAttach eobAttach) {
			if(eobAttach==null) {
				throw new ODException(Lans.g("ClaimAttaches","No EOB file."));
			}
			if(ClaimAttachStore.IsOn) {//READS-RD6
				AttachBytesRouted(claimNumDental,() => ClaimAttachStore.ReadEobFile(eobAttach.EobAttachNum,int.MaxValue)??throw new ODException(Lans.g("ClaimAttaches","No EOB file.")),
					Path.GetExtension(eobAttach.FileName),ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+Path.GetFileName(eobAttach.FileName));
				return;
			}
			AttachFileRouted(claimNumDental,EobAttaches.GetPath(eobAttach.EobAttachNum),
				ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+Path.GetFileName(eobAttach.FileName));
		}

		///<summary>The file given to the OpenPMS API, then its row on the claim. A file whose row was refused is taken away by the API after some days.</summary>
		private static void AttachBytesRouted(long claimNum,Func<byte[]> funcRead,string extension,string displayedFileName) {
			try {
				string actualFileName=ClaimAttachStore.Give(claimNum,displayedFileName,extension,funcRead(),Guid.NewGuid());
				ApiClaims.CreateClaimAttach(claimNum,actualFileName,displayedFileName,isMedicalEob:true);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: an EOB was not attached to claim "+claimNum.ToString(CultureInfo.InvariantCulture)+": "+ex.ToLogLine());
				throw new ODException(ClaimsAreaRouted.GetPlainText(ex),ex);
			}
		}

		///<summary>The files picked during a request's questions, attached after it succeeded (AttachFileRouted, the displayed name "MedicalEOB_"
		///and the file's name, as the program's picker names it). Each failure goes to actionShowError and the next is tried, as MedicalEobL's
		///TryAttach does.</summary>
		public static void AttachPicked(MedicalEobAsking medicalEobAsking,Action<Exception> actionShowError) {
			medicalEobAsking.Finish();
			foreach((long claimNum,string filePath) picked in medicalEobAsking.ListPicked) {
				try {
					AttachFileRouted(picked.claimNum,picked.filePath,ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+Path.GetFileName(picked.filePath));
				}
				catch(Exception ex) when(ex is ODException || ex is IOException || ex is UnauthorizedAccessException) {
					actionShowError(ex);
				}
			}
		}
	}
}
