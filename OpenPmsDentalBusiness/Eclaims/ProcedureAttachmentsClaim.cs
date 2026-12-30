// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): a new claim carries its procedures' completed attachments. When the program
// makes a claim (ClaimL.CreateClaim, every path into AccountModules.CreateClaim but a preauthorization) and the OpenPMS API serves the
// procedures' attachments, each procedure's Completed images become the claim's attachments (claimattach rows and their files, as Attach Images
// writes them: the image as the Imaging module shows it, a DICOM file as an 8-bit JPEG copy) and their narratives the claim's narrative, joined in
// the claim's procedure order. Copied once, as the claim is made; later changes go through Edit Claim (and reopen the claim's completion in the
// API). Not served or not set up: the claim is made as before. Not answering, or refusing the read: the claim is made without them, which is said once
// for all the claims of the action, with a line in the failure log (SILENT-READS). The program writes no security log for a completion: the API does.
// The log gets numbers only, never a narrative.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What a new claim takes from its procedures' completed attachments.</summary>
	public sealed class ProcedureAttachmentsCarried {
		///<summary>The images, each once, in the claim's procedure order.</summary>
		public List<long> ListDocNums=new List<long>();
		///<summary>The narratives, each trimmed, joined by a line break in the claim's procedure order; "" when none.</summary>
		public string Narrative="";
	}

	///<summary>One image made into a claim attachment: its row (no ClaimNum yet) and its kind (ClaimAttachKinds).</summary>
	public sealed class ProcedureAttachmentsClaimFile {
		public ClaimAttach ClaimAttach=new ClaimAttach();
		public ImageType ImageType;
	}

	///<summary>How the copy onto one new claim ended (CopyToClaim).</summary>
	public sealed class ProcedureAttachmentsCopy {
		///<summary>The attachments of the claim's procedures, or of some of them, could not be read and are not on it: for the caller to say once for all
		///the claims of the action (GetNotReadText).</summary>
		public bool IsNotRead;
		///<summary>What else staff must know of this claim ("" when nothing): pictures that could not be attached.</summary>
		public string Message="";
	}

	public static class ProcedureAttachmentsClaim {
		public const string NARRATIVE_SEPARATOR="\r\n";

		///<summary>Only completed attachments are carried; a procedure needing nothing, still needed or a draft carries nothing. listInClaimOrder:
		///each procedure's read in the claim's order (null for one not read).</summary>
		public static ProcedureAttachmentsCarried GetCarried(IEnumerable<ProcedureAttachments?> listInClaimOrder) {
			ProcedureAttachmentsCarried carried=new ProcedureAttachmentsCarried();
			List<string> listNarratives=new List<string>();
			foreach(ProcedureAttachments? procedureAttachments in listInClaimOrder) {
				if(procedureAttachments==null || procedureAttachments.State!=ProcedureAttachmentsClient.StateCompleted) {
					continue;
				}
				foreach(long docNum in procedureAttachments.DocNums) {
					if(docNum>0 && !carried.ListDocNums.Contains(docNum)) {
						carried.ListDocNums.Add(docNum);
					}
				}
				string narrative=(procedureAttachments.Narrative??"").Trim();
				if(narrative!="" && !listNarratives.Contains(narrative,StringComparer.Ordinal)) {
					listNarratives.Add(narrative);
				}
			}
			carried.Narrative=string.Join(NARRATIVE_SEPARATOR,listNarratives);
			return carried;
		}

		///<summary>The claim's narrative with the carried one after what it already has (a new claim normally has none).</summary>
		public static string JoinNarrative(string? narrativeClaim,string narrativeCarried) {
			string claimText=(narrativeClaim??"").Trim();
			if(narrativeCarried=="") {
				return narrativeClaim??"";
			}
			return claimText=="" ? narrativeCarried : claimText+NARRATIVE_SEPARATOR+narrativeCarried;
		}

		///<summary>The claim's procedures in its order (the claim lines' LineNumber, as the claim form and the 837 list them), each once.</summary>
		public static List<long> GetProcNumsInClaimOrder(IEnumerable<ClaimProc> listClaimProcsForClaim) {
			return listClaimProcsForClaim.Where(x => x.ProcNum>0).OrderBy(x => x.LineNumber).ThenBy(x => x.ClaimProcNum).Select(x => x.ProcNum)
				.Distinct().ToList();
		}

		///<summary>Off the UI thread, right after the claim is made: reads its procedures' attachments from the API and carries the completed ones
		///(ApplyToClaim). A preauthorization carries nothing, and the API not serving the feature leaves the claim as made, with nothing to tell. What
		///could not be read (no answer, or the read refused) is not on the claim: IsNotRead, with a line in the failure log (numbers only).</summary>
		public static ProcedureAttachmentsCopy CopyToClaim(Claim claim,ProcedureAttachmentsClient procedureAttachmentsClient,
			Func<SystemCapabilities?> funcCapabilities)
		{
			ProcedureAttachmentsCopy procedureAttachmentsCopy=new ProcedureAttachmentsCopy();
			if(claim==null || claim.ClaimNum==0 || claim.ClaimType=="PreAuth") {
				return procedureAttachmentsCopy;
			}
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=funcCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-AUTO-3: claim "+claim.ClaimNum+" was made without its procedures' attachments, the capabilities could not be read: "
					+ex.ToLogLine());
				FailureLog.Write("Claim "+claim.ClaimNum+" was made without the attachments chosen for its procedures: the OpenPMS API could not be asked",ex);
				procedureAttachmentsCopy.IsNotRead=true;
				return procedureAttachmentsCopy;
			}
			if(systemCapabilities==null) {//the session is open, but what the API serves could not be read
				FailureLog.Write("Claim "+claim.ClaimNum+" was made without the attachments chosen for its procedures: what the OpenPMS API serves could not be read");
				procedureAttachmentsCopy.IsNotRead=true;
				return procedureAttachmentsCopy;
			}
			if(!ProcedureAttachmentsClient.IsServed(systemCapabilities)) {
				return procedureAttachmentsCopy;
			}
			List<long> listProcNums=GetProcNumsInClaimOrder(ClaimProcs.RefreshForClaim(claim.ClaimNum));
			Dictionary<long,ProcedureAttachments> dictRead=new Dictionary<long,ProcedureAttachments>();
			ApiException? apiExceptionLast=null;
			foreach(long procNum in listProcNums) {
				try {
					dictRead[procNum]=procedureAttachmentsClient.Get(procNum).Value;
				}
				catch(ApiException ex) {
					ApiLog.Write("CH-AUTO-3: the attachments of procedure "+procNum+" for claim "+claim.ClaimNum+" could not be read: "+ex.ToLogLine());
					apiExceptionLast=ex;
					if(ex is ApiUnavailableException || ex is ApiConfigurationException) {
						break;//the API went away: the others are not asked for
					}
				}
			}
			if(apiExceptionLast!=null) {
				procedureAttachmentsCopy.IsNotRead=true;
				FailureLog.Write("Claim "+claim.ClaimNum+" was made without the attachments chosen for procedures "
					+string.Join(", ",listProcNums.Where(x => !dictRead.ContainsKey(x)))+": they could not be read from the OpenPMS API",apiExceptionLast);
			}
			//What was read is carried all the same: the message says to add what is missing.
			procedureAttachmentsCopy.Message=ApplyToClaim(claim,listProcNums,x => dictRead.TryGetValue(x,out ProcedureAttachments? value) ? value : null,
				x => MakeClaimFile(x,claim.ClaimNum));
			return procedureAttachmentsCopy;
		}

		///<summary>SILENT-READS: what staff are told, once for all the claims of an action whose attachments could not be read (CopyToClaim's IsNotRead).
		///areMoreToCome: the same action makes further claims after this message; they are not said again.</summary>
		public static string GetNotReadText(int countClaims,bool areMoreToCome=false) {
			string text=countClaims==1
				? Lans.g("ProcedureAttachments","The claim is made, but attachments that the provider chose for its procedures could not be read and are not on it.")
				: countClaims.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("ProcedureAttachments",
					"claims are made, but attachments that the provider chose for their procedures could not be read and are not on them.");
			if(areMoreToCome) {
				text+=" "+Lans.g("ProcedureAttachments","The claims for the patient's other insurance, made next, may be without them too.");
			}
			return text+" "+Lans.g("ProcedureAttachments","Add them in Edit Claim.");
		}

		///<summary>SILENT-READS: the one message after a batch of claims, "" when there is nothing to say: how many claims are without attachments that
		///could not be read and whose they are, then what else is to be known, each line with its patient. Each patient once.</summary>
		public static string GetBatchText(int countNotRead,IEnumerable<string> listNamesNotRead,IEnumerable<string> listOthers) {
			List<string> listParts=new List<string>();
			if(countNotRead>0) {
				listParts.Add(GetNotReadText(countNotRead)+"\r\n"+string.Join("\r\n",listNamesNotRead.Distinct()));
			}
			string others=string.Join("\r\n",listOthers);
			if(others!="") {
				listParts.Add(others);
			}
			return string.Join("\r\n\r\n",listParts);
		}

		///<summary>Carries the completed attachments of the claim's procedures (listProcNumsInClaimOrder, funcRead: each one's read or null) onto the
		///claim and saves it (Claims.Update, which writes the claimattach rows): the images, each made into a file by funcMakeFile (null when it
		///could not be: told, the others still carried; an image of another patient is refused), and the narratives. Returns "" or what to tell staff.
		///</summary>
		public static string ApplyToClaim(Claim claim,List<long> listProcNumsInClaimOrder,Func<long,ProcedureAttachments?> funcRead,
			Func<Document,ProcedureAttachmentsClaimFile?> funcMakeFile)
		{
			ProcedureAttachmentsCarried carried=GetCarried(listProcNumsInClaimOrder.Select(funcRead));
			if(carried.ListDocNums.Count==0 && carried.Narrative=="") {
				return "";
			}
			List<ProcedureAttachmentsClaimFile> listFiles=new List<ProcedureAttachmentsClaimFile>();
			int countFailed=0;
			foreach(long docNum in carried.ListDocNums) {
				Document? document=Documents.GetByNum(docNum,doReturnNullIfNotFound:true);
				if(document==null || document.PatNum!=claim.PatNum) {
					ApiLog.Write("CH-AUTO-3: image "+docNum+" was not carried onto claim "+claim.ClaimNum+": not found for the claim's patient.");
					countFailed++;
					continue;
				}
				ProcedureAttachmentsClaimFile? claimFile=funcMakeFile(document);
				if(claimFile==null) {
					countFailed++;
					continue;
				}
				listFiles.Add(claimFile);
			}
			claim.Attachments??=new List<ClaimAttach>();
			foreach(ProcedureAttachmentsClaimFile claimFile in listFiles) {
				claimFile.ClaimAttach.ClaimNum=claim.ClaimNum;
				claim.Attachments.Add(claimFile.ClaimAttach);
			}
			claim.Narrative=JoinNarrative(claim.Narrative,carried.Narrative);
			Claims.Update(claim);
			foreach(ProcedureAttachmentsClaimFile claimFile in listFiles) {
				ClaimAttachKinds.Upsert(claimFile.ClaimAttach.ActualFileName,claimFile.ImageType);
			}
			ApiLog.Write("CH-AUTO-3: claim "+claim.ClaimNum+" carries "+listFiles.Count+" image(s)"+(carried.Narrative=="" ? "" : " and a narrative")
				+" from its procedures' completed attachments"+(countFailed>0 ? ", "+countFailed+" image(s) not carried" : "")+".");
			if(countFailed==0) {
				return "";
			}
			return Lans.g("ProcedureAttachments","Some pictures the provider chose could not be attached to the new claim")+" ("+countFailed
				.ToString(CultureInfo.CurrentCulture)+"). "+Lans.g("ProcedureAttachments","Attach them in Edit Claim (Attach Images).");
		}

		///<summary>The claim attachment of an image, as Attach Images makes it: the image as the Imaging module shows it (ClaimAttachImage), a DICOM file
		///as an 8-bit JPEG copy (ClaimAttachDicom), written under a new name into the attachments folder, local or in cloud storage. Null, logged with
		///the document's number, when it cannot be read or written, or the images are kept in the database.</summary>
		public static ProcedureAttachmentsClaimFile? MakeClaimFile(Document document) {
			return MakeClaimFile(document,0);
		}

		///<summary>claimNum: the claim it is for, 0 while that is not known.</summary>
		public static ProcedureAttachmentsClaimFile? MakeClaimFile(Document document,long claimNum) {
			bool isReadThroughApi=ClaimAttachPictureReads.IsOn;
			if(!isReadThroughApi && PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				ApiLog.Write("CH-AUTO-3: image "+document.DocNum+" was not carried: the images are kept in the database.");
				return null;
			}
			try {
				string patFolder=isReadThroughApi ? "" : ImageStore.GetPatientFolder(Patients.GetPat(document.PatNum),ImageStore.GetPreferredAtoZpath());
				byte[]? arrayBytes;
				string displayedFileName=document.FileName;
				string extension;
				if(isReadThroughApi) {//READS-IMAGES: as Attach Images gets it
					ClaimAttachPictureFile claimAttachPictureFile=ClaimAttachPictureReads.Read(document.PatNum,claimNum,document.DocNum);
					arrayBytes=claimAttachPictureFile.FileBytes;
					extension=claimAttachPictureFile.Extension;
					displayedFileName=claimAttachPictureFile.DisplayedFileName;
				}
				else if(ClaimAttachDicom.IsDicomFileName(document.FileName)) {
					ClaimAttachDicomFile? claimAttachDicomFile=ClaimAttachDicom.BuildClaimAttachFile(document,patFolder,DocumentAdjusts.GetSettings(document));
					arrayBytes=claimAttachDicomFile?.FileBytes;
					displayedFileName=claimAttachDicomFile?.DisplayedFileName??document.FileName;
					extension=ClaimAttachDicom.JpegExtension;
				}
				else {
					if(!ImageHelper.HasImageExtension(document.FileName)) {
						ApiLog.Write("CH-AUTO-3: image "+document.DocNum+" was not carried: not an image file.");
						return null;
					}
					string path=StoredFiles.GetPath(patFolder,document);
					byte[]? arrayBytesFile=CloudStorage.IsCloudStorage ? CloudStorage.Download(patFolder,document.FileName) : File.ReadAllBytes(path);
					arrayBytes=arrayBytesFile==null || arrayBytesFile.Length==0 ? null : ClaimAttachImage.BuildFileBytes(document,arrayBytesFile);
					extension=ClaimAttachImage.GetAttachExtension(document);
				}
				if(arrayBytes==null || arrayBytes.Length==0) {
					ApiLog.Write("CH-AUTO-3: image "+document.DocNum+" was not carried: its file is empty or missing.");
					return null;
				}
				DateTime dateTimeNow=DateTime.Now;
				string actualFileName=dateTimeNow.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"_"+dateTimeNow.TimeOfDay.Ticks.ToString(CultureInfo.InvariantCulture)
					+Random.Shared.Next(1000).ToString(CultureInfo.InvariantCulture)+document.DocNum.ToString(CultureInfo.InvariantCulture)+extension;
				string attachPath=EmailAttaches.GetAttachPath();
				if(CloudStorage.IsCloudStorage) {
					CloudStorage.Upload(attachPath,actualFileName,arrayBytes);
				}
				else {
					File.WriteAllBytes(ODFileUtils.CombinePaths(attachPath,actualFileName),arrayBytes);
				}
				return new ProcedureAttachmentsClaimFile {
					ClaimAttach=new ClaimAttach { DisplayedFileName=displayedFileName,ActualFileName=actualFileName },
					ImageType=ClaimAttachKinds.GetKindOfDocument(document.ImgType,document.FileName),
				};
			}
			catch(Exception ex) when(ex is ApiException || ex is IOException || ex is UnauthorizedAccessException || ex is ODException || ex is ApplicationException
				|| ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)
			{
				ApiLog.Write("CH-AUTO-3: image "+document.DocNum+" was not carried: "+ex.GetType().Name);
				return null;
			}
		}
	}
}
