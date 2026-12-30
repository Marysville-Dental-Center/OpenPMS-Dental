using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using CodeBase;
using OpenPmsDentalBusiness.FileIO;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class MedLabs{
		///<summary>Gets one MedLab from the db.</summary>
		public static MedLab GetOne(long medLabNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<MedLab>(MethodBase.GetCurrentMethod(),medLabNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 6
				return Api.Clinical.MedLabReportData.Read(medLabNum)?.MedLabs.Find(x => x.MedLabNum==medLabNum);
			}
			return Crud.MedLabCrud.SelectOne(medLabNum);
		}

		///<summary>Get all MedLab objects for a specific patient from the database.  Can return an empty list.</summary>
		public static List<MedLab> GetForPatient(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<MedLab>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM medlab WHERE PatNum="+POut.Long(patNum);
			return Crud.MedLabCrud.SelectMany(command);
		}

		public static int GetCountForPatient(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT COUNT(*) FROM medlab WHERE PatNum="+POut.Long(patNum);
			return PIn.Int(Db.GetCount(command));
		}

		///<summary>Get unique MedLab orders, grouped by PatNum, ProvNum, and SpecimenID.  Also returns the most recent DateTime the results
		///were released from the lab and a list of test descriptions ordered.  Orders without that DateTime are always included.  If includeNoPat==true, the lab orders not attached to a patient will be 
		///included.  Filtered by MedLabs for the list of clinics supplied based on the medlab.PatAccountNum=clinic.MedLabAccountNum.  ClinicNum 0 will
		///be for those medlabs with PatAccountNum that does not match any of the MedLabAccountNums set for a clinic.  listSelectedClinics is already
		///filtered to only those clinics for which the current user has permission to access based on ClinicIsRestricted.  If clinics are not enabled,
		///listSelectedClinics will contain 0 and all medlabs will be returned.</summary>
		public static List<MedLab> GetOrdersForPatient(Patient patient,bool includeNoPat,bool onlyNoPat,DateTime dateReportedStart,DateTime dateReportedEnd,
			List<Clinic> listClinicsSelected)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<MedLab>>(MethodBase.GetCurrentMethod(),patient,includeNoPat,onlyNoPat,dateReportedStart,dateReportedEnd,
					listClinicsSelected);
			}
			//include all patients unless a patient is specified.
			string patNumClause="medlab.PatNum>0";
			if(patient!=null) {
				patNumClause="medlab.PatNum="+POut.Long(patient.PatNum);
			}
			//do not include patnum=0 unless specified.
			if(includeNoPat) {
				patNumClause+=" OR medlab.PatNum=0";
			}
			if(onlyNoPat) {
				patNumClause="medlab.PatNum=0";
			}
			List<string> listWhereClauseStrs=new List<string>();
			if(PrefC.HasClinicsEnabled) {
				List<string> listAllClinicAcctNums=Clinics.GetWhere(x => !string.IsNullOrWhiteSpace(x.MedLabAccountNum)).Select(x => x.MedLabAccountNum).ToList();
				if(listClinicsSelected.Any(x => x.ClinicNum==0) && listAllClinicAcctNums.Count>0) {//include "Unassigned" medlabs
					listWhereClauseStrs.Add("medlab.PatAccountNum NOT IN ("+string.Join(",",listAllClinicAcctNums.Select(x => "'"+POut.String(x)+"'"))+")");
				}
				bool isUnassignedSelected=listClinicsSelected.Any(x => x.ClinicNum==0);
				listClinicsSelected.RemoveAll(x => x.ClinicNum<=0 || string.IsNullOrWhiteSpace(x.MedLabAccountNum));
				if(listClinicsSelected.Count>0) {
					listWhereClauseStrs.Add("medlab.PatAccountNum IN ("+string.Join(",",listClinicsSelected.Select(x => "'"+POut.String(x.MedLabAccountNum)+"'"))+")");
				}
				else if(!isUnassignedSelected) {
					listWhereClauseStrs.Add("FALSE");//none of the clinics selected has an account number, so no lab is theirs
				}
			}
			string command="SELECT MAX(CASE WHEN medlab.DateTimeReported=maxDate.DateTimeReported THEN MedLabNum ELSE 0 END) AS MedLabNum,"
				+"SendingApp,SendingFacility,medlab.PatNum,medlab.ProvNum,PatIDLab,PatIDAlt,PatAge,PatAccountNum,PatFasting,medlab.SpecimenID,"
				+"SpecimenIDFiller,ObsTestID,ObsTestLoinc,ObsTestLoincText,DateTimeCollected,TotalVolume,ActionCode,ClinicalInfo,"
				+"MIN(DateTimeEntered) AS DateTimeEntered,OrderingProvNPI,OrderingProvLocalID,OrderingProvLName,OrderingProvFName,SpecimenIDAlt,"
				+"maxDate.DateTimeReported,MIN(CASE WHEN medlab.DateTimeReported=maxDate.DateTimeReported THEN ResultStatus ELSE NULL END) AS ResultStatus,"
				+"ParentObsID,ParentObsTestID,NotePat,NoteLab,FileName,"
				+"MIN(CASE WHEN medlab.DateTimeReported=maxDate.DateTimeReported THEN OriginalPIDSegment ELSE NULL END) AS OriginalPIDSegment,"
				+DbHelper.GroupConcat("ObsTestDescript",distinct:true,separator:"\r\n")+" AS ObsTestDescript "
				+"FROM medlab "
				+"INNER JOIN ("
					+"SELECT PatNum,ProvNum,SpecimenID,MAX(DateTimeReported) AS DateTimeReported "
					+"FROM medlab "
					+"WHERE ("+patNumClause+") " //Ex: WHERE (medlab.PatNum>0 OR medlab.Patnum=0)
					+"GROUP BY PatNum,ProvNum,SpecimenID "
					+"HAVING "+DbHelper.DtimeToDate("MAX(DateTimeReported)")+" BETWEEN "+POut.Date(dateReportedStart)+" AND "+POut.Date(dateReportedEnd)
						+" OR MAX(DateTimeReported)<'1880-01-01' "//without a date it would be in no list
				+") maxDate ON maxDate.PatNum=medlab.PatNum AND maxDate.ProvNum=medlab.ProvNum AND maxDate.SpecimenID=medlab.SpecimenID ";
			if(PrefC.HasClinicsEnabled && listWhereClauseStrs.Count>0) {
				command+="WHERE ("+string.Join(" OR ",listWhereClauseStrs)+") ";
			}
			command+="GROUP BY medlab.PatNum,medlab.ProvNum,medlab.SpecimenID "
				+"ORDER BY maxDate.DateTimeReported DESC,medlab.SpecimenID,MedLabNum";//most recently received lab on top, with all for a specific specimen together
			DataTable table=Db.GetTable(command);
			List<MedLab> listMedLabs=Crud.MedLabCrud.TableToList(table);
			for(int i=0;i<listMedLabs.Count;i++) {
				listMedLabs[i].IsStatusMissing=IsStatusMissing(table.Rows[i]);
			}
			return listMedLabs;
		}

		///<summary>Whether a row of medlab or medlabresult has no status that a laboratory can send.  The row's ResultStatus is then C, Corrected, as the first of the list.</summary>
		public static bool IsStatusMissing(DataRow dataRow) {
			Meth.NoCheckMiddleTierRole();
			return !Enum.GetNames(typeof(ResultStatus)).Contains(dataRow["ResultStatus"].ToString());
		}

		///<summary>Get MedLabs for a specific patient and a specific SpecimenID, SpecimenIDFiller combination.
		///Ordered by DateTimeReported descending, MedLabNum descending so the most recently reported/processed message is first in the list.
		///If using random primary keys, this information may be incorectly ordered, but that is only an annoyance and this function should still work.</summary>
		public static List<MedLab> GetForPatAndSpecimen(long patNum,string specimenID,string specimenIDFiller) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<MedLab>>(MethodBase.GetCurrentMethod(),patNum,specimenID,specimenIDFiller);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 6
				return Api.Clinical.MedLabReads.ReadOfSpecimen(patNum,specimenID,specimenIDFiller);
			}
			string command="SELECT * FROM medlab WHERE PatNum="+POut.Long(patNum)+" "
				+"AND SpecimenID='"+POut.String(specimenID)+"' "
				+"AND SpecimenIDFiller='"+POut.String(specimenIDFiller)+"' "
				+"ORDER BY DateTimeReported DESC,MedLabNum DESC";
			return Crud.MedLabCrud.SelectMany(command);
		}

		///<summary>True when each of these orders, just read from one message, is there a second time from the same patient segment, with the same status and reported time: the same message was read before.  medLabLast is
		///the last of them, which is not in the database yet with what the message says.</summary>
		public static bool IsMessageThereAlready(List<long> listMedLabNums,MedLab medLabLast) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listMedLabNums,medLabLast);
			}
			string medLabNums=string.Join(",",listMedLabNums.Select(x => POut.Long(x)));
			string command="SELECT COUNT(*) FROM medlab WHERE PatNum="+POut.Long(medLabLast.PatNum)+" AND MedLabNum NOT IN("+medLabNums+") AND SpecimenID='"+POut.String(medLabLast.SpecimenID)+"' "
				+"AND SpecimenIDFiller='"+POut.String(medLabLast.SpecimenIDFiller)+"' AND ObsTestID='"+POut.String(medLabLast.ObsTestID)+"' AND DateTimeReported="+POut.DateT(medLabLast.DateTimeReported)+" "
				+"AND ResultStatus='"+POut.String(medLabLast.ResultStatus.ToString())+"' AND OriginalPIDSegment='"+POut.String(medLabLast.OriginalPIDSegment)+"'";
			if(Db.GetCount(command)=="0") {
				return false;
			}
			command="SELECT COUNT(*) FROM medlab medlabnew WHERE medlabnew.MedLabNum IN("+medLabNums+") AND medlabnew.MedLabNum!="+POut.Long(medLabLast.MedLabNum)+" "
				+"AND NOT EXISTS(SELECT * FROM medlab WHERE medlab.PatNum=medlabnew.PatNum "
				+"AND medlab.MedLabNum NOT IN("+medLabNums+") AND medlab.SpecimenID=medlabnew.SpecimenID AND medlab.SpecimenIDFiller=medlabnew.SpecimenIDFiller AND medlab.ObsTestID=medlabnew.ObsTestID "
				+"AND medlab.DateTimeReported=medlabnew.DateTimeReported AND medlab.ResultStatus=medlabnew.ResultStatus AND medlab.OriginalPIDSegment=medlabnew.OriginalPIDSegment)";
			return Db.GetCount(command)=="0";
		}

		public static void UpdateFileNames(List<long> listMedLabNums,string fileNameNew) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listMedLabNums,fileNameNew);
				return;
			}
			string command="UPDATE medlab SET FileName='"+POut.String(fileNameNew)+"' WHERE MedLabNum IN("+string.Join(",",listMedLabNums)+")";
			Db.NonQ(command);
		}

		///<summary></summary>
		public static long Insert(MedLab medLab){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				medLab.MedLabNum=Meth.GetLong(MethodBase.GetCurrentMethod(),medLab);
				return medLab.MedLabNum;
			}
			return Crud.MedLabCrud.Insert(medLab);
		}

		///<summary>Writes what differs from the row in the database.</summary>
		public static void Update(MedLab medLab){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),medLab);
				return;
			}
			MedLab medLabOld=GetOne(medLab.MedLabNum);
			if(medLabOld!=null) {//Else there is no row to write to.
				Update(medLab,medLabOld);
			}
		}

		///<summary>Writes only the columns that changed.</summary>
		public static void Update(MedLab medLab,MedLab medLabOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),medLab,medLabOld);
				return;
			}
			Crud.MedLabCrud.Update(medLab,medLabOld);
		}

		///<summary>The provider who ordered the lab, in medLab and in the database, where nothing else of it is written: what the laboratory did not send (its status, its action code) is
		///read as the first value of its list, and is not to be stored as if it had been sent.  Routed (MA-ROUTE-CHART), LabSaves.SetMedLabProvider has saved it for the whole specimen.</summary>
		public static void SetOrderingProvider(MedLab medLab,Provider provider) {
			MedLab medLabOld=medLab.Copy();
			medLab.OrderingProvLName=provider.LName;
			medLab.OrderingProvFName=provider.FName;
			medLab.OrderingProvNPI=provider.NationalProvID;
			medLab.OrderingProvLocalID=provider.ProvNum.ToString();
			medLab.ProvNum=provider.ProvNum;
			if(!Api.Clinical.ClinicalCalls.IsRouted()) {
				Update(medLab,medLabOld);
			}
		}

		///<summary>Sets the PatNum column on MedLabs with MedLabNum in list.  Used when manually assigning/moving MedLabs to a patient.</summary>
		public static void UpdateAllPatNums(List<long> listMedLabNums,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listMedLabNums,patNum);
				return;
			}
			if(listMedLabNums.Count<1) {
				return;
			}
			Api.Clinical.ClinicalCalls.CheckDirect("MedLabs.UpdateAllPatNums");//routed, LabSaves.MoveMedLabs
			string command="UPDATE medlab SET PatNum="+POut.Long(patNum)+" WHERE MedLabNum IN("+String.Join(",",listMedLabNums)+")";
			Db.NonQ(command);
		}

		///<summary>The path of a message in the image folder by its stored name (MedLab.FileName), as that folder is spelled. Null when the name leaves the folder ("..", a drive, a share)
		///or is blank: it is then no message of this program.</summary>
		public static string GetMessagePath(string fileName) {
			Meth.NoCheckMiddleTierRole();
			string folder=ImageStore.GetPreferredAtoZpath();
			return PathInside.GetPath(folder,fileName)==null ? null : FileAtoZ.CombinePaths(folder,fileName);
		}

		///<summary>Throws when the message cannot be read, also for a name that leaves the image folder.</summary>
		public static string ReadMessage(string fileName) {
			Meth.NoCheckMiddleTierRole();
			return FileAtoZ.ReadAllText(GetMessagePath(fileName)??throw new IOException("The name of the message is not one inside the image folder."));
		}

		///<summary>Reprocess the original HL7 msgs for any MedLabs with PatNum 0, creates the embedded PDF files from the base64 text in the ZEF segments
		///<para>The old method used when parsing MedLab HL7 msgs was to wait to extract these files until the msg was manually associated with a patient.
		///Associating the MedLabs to a patient and reprocessing the HL7 messages using middle tier was very slow.</para>
		///<para>The new method is to create the PDF files and save them in the image folder in a subdirectory called "MedLabEmbeddedFiles" if a patient
		///isn't located from the details in the PID segment of the message.  Associating the MedLabs to a pat is now just a matter of moving the files to
		///the pat's image folder and updating the PatNum columns.  All files are now extracted and stored, either in a pat's folder or in the
		///"MedLabEmbeddedFiles" folder, by the HL7 service.</para>
		///<para>This will reprocess all HL7 messages for MedLabs with PatNum=0 and replace the MedLab, MedLabResult, MedLabSpecimen, and MedLabFacAttach
		///rows as well as create any embedded files and insert document table rows.  The document table rows will have PatNum=0, just like the MedLabs,
		///if a pat is still not located with the details in the PID segment.  Once the user manually attaches the MedLab to a patient, all rows will be
		///updated with the correct PatNum and the embedded PDFs will be moved to the pat's image folder.  The document.FileName column will contain the
		///name of the file, regardless of where it is located.  The file name will be updated to a relevant name for the folder in which it is located.
		///i.e. in the MedLabEmbeddedFiles directory it may be named 3YG8Z420150909100527.pdf, but once moved to a pat's folder it will be renamed to
		///something like PatientAustin375.pdf and the document.FileName column will be the current name.</para>
		///<para>If storing images in the db, the document table rows will contain the base64 text version of the PDFs with PatNum=0 and will be updated
		///with the correct PatNum once associated.  The FileName will be just the extension ".pdf" until it is associated with a patient at which time it
		///will be updated to something like PatientAustin375.pdf.</para>
		///<para>Throws ODException when the image folder cannot be reached, or no MedLab definition is enabled: it is then still to be done.</para></summary>
		public static int Reconcile() {
			Meth.NoCheckMiddleTierRole();
			return ReconcileOld()[0];
		}

		///<summary>Reconcile, and how many messages went into a chart by its number with another name or birth date: { failed, differing }.  The reading raises no alerts for them.</summary>
		public static List<int> ReconcileOld() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<int>>(MethodBase.GetCurrentMethod());
			}
			Api.Clinical.ClinicalCalls.CheckDirect("MedLabs.ReconcileOld");//routed, LabSaves.ReconcileMedLabs
			string command="SELECT * FROM medlab WHERE PatNum=0";
			List<MedLab> listMedLabs=Crud.MedLabCrud.SelectMany(command);
			if(listMedLabs.Count<1) {
				return new List<int> { 0,0 };
			}
			if(!IsImageFolderThere()) {
				throw GetExceptionNoFolder();
			}
			List<long> listMedLabNumsNew=new List<long>();//used to delete old MedLab objects after creating these new ones from the HL7 message text
			int failedCount=0;
			int countDiffering=0;
			List<string> listPathsFailed=new List<string>();//the MedLabs of these messages are kept
			List<string> listPaths=listMedLabs.Select(x => x.FileName).Distinct().ToList();
			//All messages are read and checked before the first one is written, so that a message that is refused does not leave the reading half done.
			foreach(string relativePath in listPaths) {
				MessageHL7 messageHL7=ReadArchivedMessage(relativePath);
				if(messageHL7==null || MessageParserMedLab.GetRefusal(messageHL7)!=null) {//throws when no definition is enabled
					failedCount++;
					listPathsFailed.Add(relativePath);
				}
			}
			if(listPathsFailed.Count>0 && !IsImageFolderThere()) {//it went away while they were read: nothing is written yet
				throw GetExceptionNoFolder();
			}
			bool isFolderGone=false;
			foreach(string relativePath in listPaths.FindAll(x => !listPathsFailed.Contains(x))) {
				MessageHL7 messageHL7=isFolderGone ? null : ReadArchivedMessage(relativePath);
				if(messageHL7==null) {//not there any more
					isFolderGone=isFolderGone || !IsImageFolderThere();//the messages left stay as they are, for the next time
					failedCount++;
					listPathsFailed.Add(relativePath);
					continue;
				}
				List<long> listMedLabNums=MessageParserMedLab.ProcessOld(messageHL7,relativePath,out int countFilesNotStored,out bool isAnotherPatient);//re-creates the documents from the ZEF segments
				countDiffering+=isAnotherPatient ? 1 : 0;
				failedCount+=countFilesNotStored;
				listMedLabNumsNew.AddRange(listMedLabNums);
				MedLabs.UpdateFileNames(listMedLabNums,relativePath);
			}
			//Delete all MedLabs, MedLabResults, MedLabSpecimens, and MedLabFacAttaches except the ones just created, and those whose message could not be read again
			//Don't delete until we successfully process the messages and have valid new MedLab objects
			listMedLabNumsNew.AddRange(listMedLabs.FindAll(x => listPathsFailed.Contains(x.FileName)).Select(x => x.MedLabNum));
			foreach(MedLab medLab in listMedLabs) {
				failedCount+=DeleteLabsAndResults(medLab,listMedLabNumsNew);
			}
			if(listPathsFailed.Count>0) {
				List<long> listMedLabNumsFailed=listMedLabs.FindAll(x => listPathsFailed.Contains(x.FileName)).Select(x => x.MedLabNum).OrderBy(x => x).ToList();
				Logger.WriteLine("The one-time reading of old medical lab messages could not read the messages of MedLabNum "+string.Join(", ",listMedLabNumsFailed)+".","MedLabReconcile");
			}
			if(isFolderGone) {
				throw GetExceptionNoFolder();
			}
			return new List<int> { failedCount,countDiffering };
		}

		///<summary>The A to Z folder itself.  With cloud storage, whether the storage answers.</summary>
		private static bool IsImageFolderThere() {
			Meth.NoCheckMiddleTierRole();//Private method.
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				return true;//there is none, and no message is archived
			}
			try {
				string path=ImageStore.GetPreferredAtoZpath();
				return !string.IsNullOrEmpty(path) && FileAtoZ.DirectoryExists(path);
			}
			catch(Exception ex) {
				ex.DoNothing();//the caller says that it is not there
				return false;
			}
		}

		private static ODException GetExceptionNoFolder() {
			Meth.NoCheckMiddleTierRole();//Private method.
			return new ODException(Lans.g("MedLabs","The image folder cannot be reached, so the old messages of the medical labs were not all read. They are read the next time Medical Labs is opened."));
		}

		///<summary>Null when it cannot be read.</summary>
		private static MessageHL7 ReadArchivedMessage(string relativePath) {
			Meth.NoCheckMiddleTierRole();//Private method.
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {//messages are not archived
				return null;
			}
			try {
				return new MessageHL7(ReadMessage(relativePath));
			}
			catch(Exception ex) {
				ex.DoNothing();//To avoid a warning message.  The ex is needed to ensure all exceptions are caught.
				return null;
			}
		}

		///<summary>Cascading delete that deletes all MedLab, MedLabResult, MedLabSpecimen, and MedLabFacAttach.
		///Also deletes any embedded PDFs that are linked to by the MedLabResults, but not a file another document names too.
		///The MedLabs and all associated results, specimens, and FacAttaches referenced by the MedLabNums in listExcludeMedLabNums will not be deleted.
		///Used for deleting old entries and keeping new ones.  The list may be empty and then all will be deleted.</summary>
		public static int DeleteLabsAndResults(MedLab medLab,List<long> listExcludeMedLabNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),medLab,listExcludeMedLabNums);
			}
			Api.Clinical.ClinicalCalls.CheckDirect("MedLabs.DeleteLabsAndResults");//routed, LabSaves.DeleteMedLabReport
			List<MedLab> listMedLabsOld=MedLabs.GetForPatAndSpecimen(medLab.PatNum,medLab.SpecimenID,medLab.SpecimenIDFiller);//patNum could be 0
			if(listExcludeMedLabNums!=null) {
				listMedLabsOld=listMedLabsOld.FindAll(x => !listExcludeMedLabNums.Contains(x.MedLabNum));
			}
			if(listMedLabsOld.Count<1) {
				return 0;
			}
			int failedCount=0;
			List<long> listLabNumsOld=listMedLabsOld.Select(x => x.MedLabNum).ToList();
			List<MedLabResult> listMedLabResultsOld=listMedLabsOld.SelectMany(x => x.ListMedLabResults).ToList();//sends one query to the db per MedLab
			MedLabFacAttaches.DeleteAllForLabsOrResults(listLabNumsOld,listMedLabResultsOld.Select(x => x.MedLabResultNum).ToList());
			MedLabSpecimens.DeleteAllForLabs(listLabNumsOld);//MedLabSpecimens have a FK to MedLabNum
			MedLabResults.DeleteAllForMedLabs(listLabNumsOld);//MedLabResults have a FK to MedLabNum
			MedLabs.DeleteAll(listLabNumsOld);
			foreach(Document document in Documents.GetByNums(listMedLabResultsOld.Select(x => x.DocNum).ToList())) {
				if(!DeleteDocument(document)) {
					failedCount++;
				}
			}
			return failedCount;
		}

		///<summary>The document of an embedded PDF with its file, unless another document names the file.  False when it could not be deleted.</summary>
		private static bool DeleteDocument(Document document) {
			Meth.NoCheckMiddleTierRole();//Private method.
			bool isFileOfAnother=Documents.IsFileOfAnother(document);
			Patient patient=Patients.GetPat(document.PatNum);
			if(patient==null) {
				Documents.Delete(document);
				//Without a patient the file is in MedLabEmbeddedFiles.
				return document.PatNum!=0 || isFileOfAnother || MessageParserMedLab.DeleteEmbeddedFile(document.FileName);
			}
			if(isFileOfAnother) {//ImageStore.DeleteDocuments would delete the file
				if(Sheets.GetForDocument(document.DocNum).Count>0) {//as there
					return false;
				}
				Documents.Delete(document);
				ImageDraws.DeleteByDocNum(document.DocNum);
				return true;
			}
			try {
				ImageStore.DeleteDocuments(new List<Document> { document },ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath()));
				return true;
			}
			catch(Exception ex) {
				ex.DoNothing();//To avoid a warning message.  The ex is needed to ensure all exceptions are caught.
				return false;
			}
		}

		///<summary>Translates enum values into human readable strings.</summary>
		public static string GetStatusDescript(ResultStatus resultStatus) {
			Meth.NoCheckMiddleTierRole();
			switch(resultStatus) {
				case ResultStatus.C:
					return "Corrected";
				case ResultStatus.F:
					return "Final";
				case ResultStatus.I:
					return "Incomplete";
				case ResultStatus.P:
					return "Preliminary";
				case ResultStatus.X:
					return "Canceled";
				default:
					return "";
			}
		}

		///<summary>Delete all of the MedLab objects by MedLabNum.</summary>
		public static void DeleteAll(List<long> listMedLabNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listMedLabNums);
				return;
			}
			string command= "DELETE FROM medlab WHERE MedLabNum IN("+String.Join(",",listMedLabNums)+")";
			Db.NonQ(command);
		}
	}
}