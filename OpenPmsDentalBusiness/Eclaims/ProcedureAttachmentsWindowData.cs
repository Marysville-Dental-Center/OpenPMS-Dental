// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): what Attachments for the Claim shows, read off the UI thread: each procedure
// as the chart has it with the OpenPMS API's read of its attachments (getProcedureAttachments), the patient's pictures as Attach Images shows them
// (ClaimAttachPictures' rows: the folders chosen for claims, the mount positions) and each procedure's choice to start with (the API's
// suggestions while nothing is chosen: ProcedureAttachmentsLogic.GetInitialChoice). The log gets numbers and codes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public sealed class ProcedureAttachmentsWindowData {
		public const string MessageNotServed="The OpenPMS API does not keep procedures' attachments in this version, so they cannot be chosen here.";
		public long PatNum;
		public List<ProcedureAttachmentsEntry> ListEntries=new List<ProcedureAttachmentsEntry>();
		///<summary>The patient's documents, the pictures among them shown (ClaimAttachPictures.Build).</summary>
		public List<Document> ListDocuments=new List<Document>();
		///<summary>The mount positions of pictures in mounts, by MountItemNum.</summary>
		public Dictionary<long,MountItem> DictMountItems=new Dictionary<long,MountItem>();
		///<summary>The image folders in their order, and those chosen for claims (none: every folder).</summary>
		public List<Def> ListDefsFolders=new List<Def>();
		public List<long> ListFolderNumsChosen=new List<long>();
		///<summary>The patient's images folder, "" when the pictures are kept in the database or it was not found (no thumbnails then).</summary>
		public string PatFolder="";
		///<summary>READS-IMAGES: the pictures by DocNum, when the images are read through the OpenPMS API; null from the database.</summary>
		public Dictionary<long,ClaimAttachPictureRow>? DictPictureRows;
		///<summary>Why there are no pictures now; "" when they were read.</summary>
		public string ErrorPictures="";
		///<summary>Why nothing is shown ("" when the window can open): the API not set up, not answering or not serving the feature.</summary>
		public string Error="";

		///<summary>Reads what the window shows for the patient's procedures (off the UI thread). Error is set and nothing else read when the API is not
		///set up, cannot be reached or does not serve the feature; a procedure whose own read fails keeps its ReadError and the others are shown.
		///toothText: the procedure's tooth as a person reads it (the practice's numbering).</summary>
		public static ProcedureAttachmentsWindowData Load(ProcedureAttachmentsClient procedureAttachmentsClient,Func<SystemCapabilities?> funcCapabilities,
			long patNum,List<long> listProcNums,Func<Procedure,string> funcToothText)
		{
			ProcedureAttachmentsWindowData data=new ProcedureAttachmentsWindowData { PatNum=patNum };
			data.Error=GetNotServedError(funcCapabilities,"patient "+patNum);
			if(data.Error!="") {
				return data;
			}
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNums.Distinct().ToList(),false).FindAll(x => x.PatNum==patNum);
			if(!data.ReadEntries(procedureAttachmentsClient,listProcNums.Distinct().Select(x => listProcedures.FirstOrDefault(y => y.ProcNum==x))
				.OfType<Procedure>(),funcToothText))
			{
				return data;
			}
			data.ReadPictures();
			return data;
		}

		///<summary>The prompt at completion (off the UI thread): of the procedures just completed (listProcNums, in the order completed), those of the
		///signed-in user's provider (userProvNum) that are complete, billed to insurance and whose attachments wait for their provider (Needed or
		///Draft), one window's data per patient, read like Load. Nothing (an empty list, the failure logged with numbers only) when the user is linked
		///to no provider, none qualifies, or the API is not set up, cannot be reached or does not serve the feature: nothing is asked and nothing
		///blocks. Other providers' procedures are left to the work list.</summary>
		public static List<ProcedureAttachmentsWindowData> LoadForPrompt(ProcedureAttachmentsClient procedureAttachmentsClient,
			Func<SystemCapabilities?> funcCapabilities,List<long> listProcNums,long userProvNum,Func<Procedure,string> funcToothText)
		{
			List<ProcedureAttachmentsWindowData> listData=new List<ProcedureAttachmentsWindowData>();
			if(userProvNum<=0 || listProcNums.Count==0) {
				return listData;
			}
			List<long> listProcNumsDistinct=listProcNums.Distinct().ToList();
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNumsDistinct,false)
				.FindAll(x => x.ProcStatus==ProcStat.C && x.ProvNum==userProvNum);
			if(listProcedures.Count==0) {
				return listData;
			}
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForProcs(listProcedures.Select(x => x.ProcNum).ToList());
			List<ProcedureToAsk> listToAsk=listProcNumsDistinct.Select(x => listProcedures.FirstOrDefault(y => y.ProcNum==x)).OfType<Procedure>()
				.Select(x => new ProcedureToAsk { ProcNum=x.ProcNum,PatNum=x.PatNum,ProvNum=x.ProvNum,
					HasInsurance=ProcedureAttachmentsLogic.HasInsurance(listClaimProcs.Where(y => y.ProcNum==x.ProcNum)) })
				.ToList();
			List<long> listProcNumsToAsk=ProcedureAttachmentsLogic.GetProcNumsToAsk(listToAsk,userProvNum);
			if(listProcNumsToAsk.Count==0) {
				return listData;
			}
			if(GetNotServedError(funcCapabilities,"the prompt")!="") {
				return listData;
			}
			foreach(long patNum in listToAsk.Where(x => listProcNumsToAsk.Contains(x.ProcNum)).Select(x => x.PatNum).Distinct()) {
				ProcedureAttachmentsWindowData data=new ProcedureAttachmentsWindowData { PatNum=patNum };
				List<Procedure> listProceduresPat=listProcNumsToAsk.Select(x => listProcedures.FirstOrDefault(y => y.ProcNum==x && y.PatNum==patNum))
					.OfType<Procedure>().ToList();
				if(!data.ReadEntries(procedureAttachmentsClient,listProceduresPat,funcToothText)) {
					return new List<ProcedureAttachmentsWindowData>();//the API went away: nothing is asked
				}
				data.ListEntries.RemoveAll(x => x.Attachments==null || !ProcedureAttachmentsClient.IsWaitingForProvider(x.Attachments.State));
				if(data.ListEntries.Count==0) {
					continue;
				}
				data.ReadPictures();
				listData.Add(data);
			}
			return listData;
		}

		///<summary>"" when the API serves the feature, else why not in staff words (logged with what was being read, numbers only).</summary>
		private static string GetNotServedError(Func<SystemCapabilities?> funcCapabilities,string forWhat) {
			try {
				return ProcedureAttachmentsClient.IsServed(funcCapabilities()) ? "" : MessageNotServed;
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-AUTO-3: the capabilities could not be read for the attachments of "+forWhat+": "+ex.ToLogLine());
				return OpenPmsApiClearinghouse.GetFailureMessage(ex);
			}
		}

		///<summary>Reads each procedure's attachments into an entry. False, with Error set, when the API is not set up or cannot be reached (nothing
		///more is read); a procedure whose own read fails keeps its ReadError and the others are read.</summary>
		private bool ReadEntries(ProcedureAttachmentsClient procedureAttachmentsClient,IEnumerable<Procedure> listProcedures,
			Func<Procedure,string> funcToothText)
		{
			foreach(Procedure procedure in listProcedures) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
				ProcedureAttachmentsEntry entry=new ProcedureAttachmentsEntry {
					ProcNum=procedure.ProcNum,ProvNum=procedure.ProvNum,ProcDate=procedure.ProcDate,ProcCode=procedureCode.ProcCode,
					Descript=procedureCode.Descript,ToothText=funcToothText(procedure),
				};
				entry.PlaceKind=ProcedureAttachmentsRows.GetPlace(procedure.ToothNum,procedure.ToothRange,procedure.Surf,out entry.PlaceKey);
				try {
					ProcedureAttachmentsRead procedureAttachmentsRead=procedureAttachmentsClient.Get(procedure.ProcNum);
					entry.Attachments=procedureAttachmentsRead.Value;
					entry.ETag=procedureAttachmentsRead.ETag;
					entry.Narrative=entry.Attachments.Narrative??"";
				}
				catch(ApiException ex) {
					ApiLog.Write("CH-AUTO-3: the attachments of procedure "+procedure.ProcNum+" could not be read: "+ex.ToLogLine());
					entry.ReadError=OpenPmsApiClearinghouse.GetFailureMessage(ex);
					if(ex is ApiUnavailableException || ex is ApiConfigurationException) {
						Error=entry.ReadError;
						return false;
					}
				}
				ListEntries.Add(entry);
			}
			return true;
		}

		///<summary>The patient's pictures, mount positions, folders and images folder, and each entry's choice to start with.</summary>
		private void ReadPictures() {
			ReadPicturesAgain();
			SetInitialChoices();
		}

		///<summary>PROC-ATTACH-UX: Refresh (off the UI thread): the patient's pictures, mount positions, folders and images folder read again (a picture
		///taken since in Imaging is shown); the choices are left as they are (ProcedureAttachmentsRows.Refresh).</summary>
		public void ReadPicturesAgain() {
			if(ClaimAttachPictureReads.IsOn) {//READS-IMAGES: each has its teeth in the list, so no mount is asked for. FALLBACK until getImagesToChoose.For Procedure: it needs the right to see claims, which a provider may lack
				ListDefsFolders=Defs.GetDefsForCategory(DefCat.ImageCats);
				ListFolderNumsChosen=ClaimAttachImageCats.GetDefNums();
				try {
					DictPictureRows=ClaimAttachPictureReads.GetRows(PatNum,0).ToDictionary(x => x.Document.DocNum);
					ListDocuments=DictPictureRows.Values.Select(x => x.Document).ToList();
					ErrorPictures="";
				}
				catch(ApiException ex) {//those of before stay
					ApiLog.Write("CH-AUTO-3: the pictures of patient "+PatNum+" could not be read: "+ex.ToLogLine());
					ErrorPictures=ex.Message;
				}
				return;
			}
			ListDocuments=Documents.GetAllWithPat(PatNum).ToList();
			DictMountItems=new Dictionary<long,MountItem>();
			if(ListDocuments.Any(x => x.MountItemNum>0)) {
				foreach(Mount mount in Mounts.GetPatientData(PatNum)) {
					foreach(MountItem mountItem in MountItems.GetItemsForMount(mount.MountNum)) {
						DictMountItems[mountItem.MountItemNum]=mountItem;
					}
				}
			}
			ListDefsFolders=Defs.GetDefsForCategory(DefCat.ImageCats);
			ListFolderNumsChosen=ClaimAttachImageCats.GetDefNums();
			PatFolder="";
			if(PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {
				try {
					PatFolder=ImageStore.GetPatientFolder(Patients.GetPat(PatNum),ImageStore.GetPreferredAtoZpath());
				}
				catch(Exception ex) when(ex is ApplicationException || ex is IOException || ex is UnauthorizedAccessException) {
					Logger.WriteLine("CH-AUTO-3: the images folder of patient "+PatNum+" was not found: "+ex.GetType().Name,"ClaimAttach");
				}
			}
		}

		///<summary>Each read entry starts with what the API keeps, or the API's suggestions while nothing is chosen.</summary>
		public void SetInitialChoices() {
			foreach(ProcedureAttachmentsEntry entry in ListEntries) {
				if(entry.Attachments==null) {
					continue;
				}
				entry.ListDocNumsChosen=ProcedureAttachmentsLogic.GetInitialChoice(entry.Attachments);
				entry.ListDocNumsStart=entry.ListDocNumsChosen.ToList();
				entry.Narrative=entry.Attachments.Narrative??"";
				entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments,entry.ListDocNumsChosen,entry.Narrative);
			}
		}
	}
}
