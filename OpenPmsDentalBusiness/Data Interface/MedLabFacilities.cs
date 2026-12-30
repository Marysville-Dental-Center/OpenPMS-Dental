using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class MedLabFacilities{
		///<summary>Checks the database for a MedLabFacility with matching name, address, city, state, zip, phone, and director title/name.
		///If the facility doesn't exist, it's inserted.  Returns the MedLabFacilityNum for the facility inserted or found.
		///Doesn't need any indexes, this runs in under a second with 100k worst case scenario rows (identical data).</summary>
		public static long InsertIfNotInDb(MedLabFacility medLabFacility) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),medLabFacility);
			}
			string command="SELECT * FROM medlabfacility "
				+"WHERE FacilityName='"+POut.String(medLabFacility.FacilityName)+"' "
				+"AND Address='"+POut.String(medLabFacility.Address)+"' "
				+"AND City='"+POut.String(medLabFacility.City)+"' "
				+"AND State='"+POut.String(medLabFacility.State)+"' "
				+"AND Zip='"+POut.String(medLabFacility.Zip)+"' "
				+"AND Phone='"+POut.String(medLabFacility.Phone)+"' "
				+"AND DirectorTitle='"+POut.String(medLabFacility.DirectorTitle)+"' "
				+"AND DirectorLName='"+POut.String(medLabFacility.DirectorLName)+"' "
				+"AND DirectorFName='"+POut.String(medLabFacility.DirectorFName)+"'";
			MedLabFacility medLabFacilityDb=Crud.MedLabFacilityCrud.SelectOne(command);
			if(medLabFacilityDb==null) {
				return Crud.MedLabFacilityCrud.Insert(medLabFacility);
			}
			return medLabFacilityDb.MedLabFacilityNum;
		}

		///<summary>Gets one MedLabFacility from the db.</summary>
		public static MedLabFacility GetOne(long medLabFacilityNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<MedLabFacility>(MethodBase.GetCurrentMethod(),medLabFacilityNum);
			}
			return Crud.MedLabFacilityCrud.SelectOne(medLabFacilityNum);
		}

		///<summary>Returns a list of MedLabFacilityNums, the order in the list will be the facility ID on the report.  Basically a local re-numbering.
		///Each message has a facility or facilities with footnote IDs, e.g. 01, 02, etc.  The results each link to the facility that performed the test.
		///But if there are multiple messages for a test order, e.g. when there is a final result for a subset of the original test results,
		///the additional message may have a facility with footnote ID of 01 that is different than the original message facility with ID 01.
		///So each ID could link to multiple facilities.  We will re-number the facilities so that each will have a unique number for this report.</summary>
		public static List<MedLabFacility> GetFacilityList(List<MedLab> listMedLabs,out List<MedLabResult> listMedLabResults) {
			Meth.NoCheckMiddleTierRole();
			listMedLabResults=GetResultsShown(listMedLabs.SelectMany(x => x.ListMedLabResults));
			List<MedLabFacAttach> listMedLabFacAttaches=MedLabFacAttaches.GetAllForResults(listMedLabResults.Select(x => x.MedLabResultNum).Distinct().ToList());
			//Usually one.  Two when the message has two laboratories with the footnote ID of the result.
			return NumberFacilities(listMedLabResults,x => listMedLabFacAttaches.FindAll(y => y.MedLabResultNum==x).OrderBy(y => y.MedLabFacAttachNum).Select(y => y.MedLabFacilityNum).ToList(),GetOne);
		}

		///<summary>The results that the window and the printed report show, of all reports of a specimen.  Reads nothing.</summary>
		///<param name="enumerableMedLabResults">Report by report.</param>
		public static List<MedLabResult> GetResultsShown(IEnumerable<MedLabResult> enumerableMedLabResults) {
			Meth.NoCheckMiddleTierRole();
			List<MedLabResult> listMedLabResults=enumerableMedLabResults.ToList();
			//A row that only has an embedded file (MessageParserMedLab.InsertResultForFile) is no result: it has no line, and must not take the heading of its order or the place of a result.
			listMedLabResults.RemoveAll(x => x.DocNum>0 && x.ObsID=="" && x.ObsText=="" && x.ObsValue=="" && x.Note=="");
			for(int i=listMedLabResults.Count-1;i>-1;i--) {//loop through backward and only keep the most final/most recent result
				if(i==0) {
					break;
				}
				if(listMedLabResults[i].ObsID==listMedLabResults[i-1].ObsID && listMedLabResults[i].ObsIDSub==listMedLabResults[i-1].ObsIDSub) {
					listMedLabResults.RemoveAt(i);
				}
			}
			listMedLabResults.OrderBy(x => x.MedLabNum).ThenBy(x => x.MedLabResultNum);
			//listResults will now only contain the most recent or most final/corrected results, sorted by the order inserted in the db
			return listMedLabResults;
		}

		///<summary>Gives each result the numbers of its laboratories on this report, and returns the laboratories in the order of these numbers.</summary>
		///<param name="funcGetFacilityNums">By MedLabResultNum: the laboratories of a result, in the order of their attachment.</param>
		public static List<MedLabFacility> NumberFacilities(List<MedLabResult> listMedLabResults,Func<long,List<long>> funcGetFacilityNums,Func<long,MedLabFacility> funcGetFacility) {
			Meth.NoCheckMiddleTierRole();
			List<MedLabFacility> listMedLabFacilities=new List<MedLabFacility>();
			for(int i=0;i<listMedLabResults.Count;i++) {
				long medLabResultNum=listMedLabResults[i].MedLabResultNum;
				List<long> listFacilityNums=funcGetFacilityNums(medLabResultNum).Distinct().ToList();
				List<string> listFacilityIds=new List<string>();
				foreach(long facilityNum in listFacilityNums) {
					if(!listMedLabFacilities.Exists(x => x.MedLabFacilityNum==facilityNum)) {
						listMedLabFacilities.Add(funcGetFacility(facilityNum));
					}
					listFacilityIds.Add((listMedLabFacilities.FindIndex(x => x.MedLabFacilityNum==facilityNum)+1).ToString().PadLeft(2,'0'));
				}
				if(listFacilityIds.Count>0) {
					listMedLabResults[i].FacilityID=string.Join(", ",listFacilityIds);
				}
			}
			return listMedLabFacilities;
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<MedLabFacility> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<MedLabFacility>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM medlabfacility WHERE PatNum = "+POut.Long(patNum);
			return Crud.MedLabFacilityCrud.SelectMany(command);
		}
		
		///<summary></summary>
		public static long Insert(MedLabFacility medLabFacility){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				medLabFacility.MedLabFacilityNum=Meth.GetLong(MethodBase.GetCurrentMethod(),medLabFacility);
				return medLabFacility.MedLabFacilityNum;
			}
			return Crud.MedLabFacilityCrud.Insert(medLabFacility);
		}

		///<summary></summary>
		public static void Update(MedLabFacility medLabFacility){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),medLabFacility);
				return;
			}
			Crud.MedLabFacilityCrud.Update(medLabFacility);
		}

		///<summary></summary>
		public static void Delete(long medLabFacilityNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),medLabFacilityNum);
				return;
			}
			string command= "DELETE FROM medlabfacility WHERE MedLabFacilityNum = "+POut.Long(medLabFacilityNum);
			Db.NonQ(command);
		}
		*/
	}
}