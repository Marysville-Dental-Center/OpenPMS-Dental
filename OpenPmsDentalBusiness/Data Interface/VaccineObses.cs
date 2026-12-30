using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class VaccineObses{
		///<summary></summary>
		public static long Insert(VaccineObs vaccineObs) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				vaccineObs.VaccineObsNum=Meth.GetLong(MethodBase.GetCurrentMethod(),vaccineObs);
				return vaccineObs.VaccineObsNum;
			}
			ClinicalCalls.CheckDirect("VaccineObses.Insert");//MA-ROUTE-CHART: EhrSaves.SaveVaccine
			return Crud.VaccineObsCrud.Insert(vaccineObs);
		}

		///<summary>Gets one VaccineObs from the db.</summary>
		public static List<VaccineObs> GetForVaccine(long vaccinePatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<VaccineObs>>(MethodBase.GetCurrentMethod(),vaccinePatNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return Api.Rows.ApiRows.List<VaccineObs>(new Api.Rows.VaccineObsFilter { VaccinePatNum=vaccinePatNum }).OrderBy(x => x.VaccineObsNumGroup).ThenBy(x => x.VaccineObsNum).ToList();
			}
			string command="SELECT * FROM vaccineobs WHERE VaccinePatNum="+POut.Long(vaccinePatNum)+" ORDER BY VaccineObsNumGroup";
			return Crud.VaccineObsCrud.SelectMany(command);
		}

		///<summary></summary>
		public static void Update(VaccineObs vaccineObs) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),vaccineObs);
				return;
			}
			ClinicalCalls.CheckDirect("VaccineObses.Update");
			Crud.VaccineObsCrud.Update(vaccineObs);
		}

		///<summary></summary>
		public static void Delete(long vaccineObsNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),vaccineObsNum);
				return;
			}
			ClinicalCalls.CheckDirect("VaccineObses.Delete");
			string command= "DELETE FROM vaccineobs WHERE VaccineObsNum = "+POut.Long(vaccineObsNum);
			Db.NonQ(command);
		}

		public static void DeleteForVaccinePat(long vaccinePatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),vaccinePatNum);
				return;
			}
			ClinicalCalls.CheckDirect("VaccineObses.DeleteForVaccinePat");
			string command="DELETE FROM vaccineobs WHERE VaccinePatNum="+POut.Long(vaccinePatNum);
			Db.NonQ(command);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<VaccineObs> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<VaccineObs>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM vaccineobs WHERE PatNum = "+POut.Long(patNum);
			return Crud.VaccineObsCrud.SelectMany(command);
		}

		///<summary>Gets one VaccineObs from the db.</summary>
		public static VaccineObs GetOne(long vaccineObsNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<VaccineObs>(MethodBase.GetCurrentMethod(),vaccineObsNum);
			}
			return Crud.VaccineObsCrud.SelectOne(vaccineObsNum);
		}
		*/
	}
}