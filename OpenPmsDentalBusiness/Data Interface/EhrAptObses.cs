using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EhrAptObses{
		///<summary></summary>
		public static List<EhrAptObs> Refresh(long aptNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrAptObs>>(MethodBase.GetCurrentMethod(),aptNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return Api.Rows.ApiRows.List<EhrAptObs>(new Api.Rows.EhrAptObsFilter { AptNum=aptNum }).OrderBy(x => x.EhrAptObsNum).ToList();
			}
			string command="SELECT * FROM ehraptobs WHERE AptNum = "+POut.Long(aptNum);
			return Crud.EhrAptObsCrud.SelectMany(command);
		}

		///<summary></summary>
		public static long Insert(EhrAptObs ehrAptObs) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				ehrAptObs.EhrAptObsNum=Meth.GetLong(MethodBase.GetCurrentMethod(),ehrAptObs);
				return ehrAptObs.EhrAptObsNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Insert(ehrAptObs);
			}
			return Crud.EhrAptObsCrud.Insert(ehrAptObs);
		}

		///<summary></summary>
		public static void Update(EhrAptObs ehrAptObs) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrAptObs);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(ehrAptObs);
				return;
			}
			Crud.EhrAptObsCrud.Update(ehrAptObs);
		}

		///<summary></summary>
		public static void Delete(long ehrAptObsNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrAptObsNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.DeleteRow<EhrAptObs>(ehrAptObsNum);
				return;
			}
			string command= "DELETE FROM ehraptobs WHERE EhrAptObsNum = "+POut.Long(ehrAptObsNum);
			Db.NonQ(command);
		}
		
		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary>Gets one EhrAptObs from the db.</summary>
		public static EhrAptObs GetOne(long ehrAptObsNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EhrAptObs>(MethodBase.GetCurrentMethod(),ehrAptObsNum);
			}
			return Crud.EhrAptObsCrud.SelectOne(ehrAptObsNum);
		}

		
		*/
	}
}