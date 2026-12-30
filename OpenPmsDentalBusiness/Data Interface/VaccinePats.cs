using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class VaccinePats{		
		///<summary></summary>
		public static List<VaccinePat> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<VaccinePat>>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return Api.Rows.ApiRows.List<VaccinePat>(new Api.Rows.VaccinePatFilter { PatNum=patNum }).OrderBy(x => x.DateTimeStart).ThenBy(x => x.VaccinePatNum).ToList();
			}
			string command="SELECT * FROM vaccinepat WHERE PatNum = "+POut.Long(patNum)+" ORDER BY DateTimeStart";
			return Crud.VaccinePatCrud.SelectMany(command);
		}

		///<summary></summary>
		public static long Insert(VaccinePat vaccinePat){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				vaccinePat.VaccinePatNum=Meth.GetLong(MethodBase.GetCurrentMethod(),vaccinePat);
				return vaccinePat.VaccinePatNum;
			}
			ClinicalCalls.CheckDirect("VaccinePats.Insert");//MA-ROUTE-CHART: EhrSaves.SaveVaccine
			return Crud.VaccinePatCrud.Insert(vaccinePat);
		}

		///<summary></summary>
		public static void Update(VaccinePat vaccinePat){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),vaccinePat);
				return;
			}
			ClinicalCalls.CheckDirect("VaccinePats.Update");
			Crud.VaccinePatCrud.Update(vaccinePat);
		}

		///<summary></summary>
		public static void Delete(long vaccinePatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),vaccinePatNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART: with its observations
				HealthSaves.DeleteRow<VaccinePat>(vaccinePatNum);
				return;
			}
			string command= "DELETE FROM vaccinepat WHERE VaccinePatNum = "+POut.Long(vaccinePatNum);
			Db.NonQ(command);
			//Delete any attached observations.
			VaccineObses.DeleteForVaccinePat(vaccinePatNum);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		
		///<summary>Gets one VaccinePat from the db.</summary>
		public static VaccinePat GetOne(long vaccinePatNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<VaccinePat>(MethodBase.GetCurrentMethod(),vaccinePatNum);
			}
			return Crud.VaccinePatCrud.SelectOne(vaccinePatNum);
		}
		*/
	}
}