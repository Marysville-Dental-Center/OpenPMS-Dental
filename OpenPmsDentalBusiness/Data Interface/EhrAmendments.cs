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
	public class EhrAmendments{
		///<summary>Gets list of all amendments for a specific patient and orders them by DateTRequest</summary>
		public static List<EhrAmendment> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrAmendment>>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return Api.Rows.ApiRows.List<EhrAmendment>(new Api.Rows.EhrAmendmentFilter { PatNum=patNum }).OrderBy(x => x.DateTRequest).ThenBy(x => x.EhrAmendmentNum).ToList();
			}
			string command="SELECT * FROM ehramendment WHERE PatNum = "+POut.Long(patNum)+" ORDER BY DateTRequest";
			return Crud.EhrAmendmentCrud.SelectMany(command);
		}

		///<summary>Gets one EhrAmendment from the db.</summary>
		public static EhrAmendment GetOne(long ehrAmendmentNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EhrAmendment>(MethodBase.GetCurrentMethod(),ehrAmendmentNum);
			}
			return Crud.EhrAmendmentCrud.SelectOne(ehrAmendmentNum);
		}

		///<summary></summary>
		public static long Insert(EhrAmendment ehrAmendment){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				ehrAmendment.EhrAmendmentNum=Meth.GetLong(MethodBase.GetCurrentMethod(),ehrAmendment);
				return ehrAmendment.EhrAmendmentNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Insert(ehrAmendment);
			}
			return Crud.EhrAmendmentCrud.Insert(ehrAmendment);
		}

		///<summary>Sets the status and the request and answer dates as Save does.  dateTRequest and dateTAcceptDeny are what the window's boxes hold, DateTime.MinValue for an empty
		///one: a new amendment then gets now as its request date, and one accepted or denied just now gets now as its answer date.</summary>
		public static void SetStatusAndDates(EhrAmendment ehrAmendment,YN isAccepted,DateTime dateTRequest,DateTime dateTAcceptDeny,DateTime dateTimeNow) {
			Meth.NoCheckMiddleTierRole();
			if(ehrAmendment.IsNew && dateTRequest==DateTime.MinValue) {
				dateTRequest=dateTimeNow;
			}
			bool isAnsweredNow=isAccepted!=YN.Unknown && (ehrAmendment.IsNew || ehrAmendment.IsAccepted!=isAccepted);
			if(isAnsweredNow && dateTAcceptDeny==DateTime.MinValue) {
				dateTAcceptDeny=dateTimeNow;
			}
			ehrAmendment.DateTRequest=dateTRequest;
			ehrAmendment.DateTAcceptDeny=dateTAcceptDeny;
			ehrAmendment.IsAccepted=isAccepted;
		}

		///<summary></summary>
		public static void Update(EhrAmendment ehrAmendment){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrAmendment);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(ehrAmendment);
				return;
			}
			Crud.EhrAmendmentCrud.Update(ehrAmendment);
		}

		///<summary></summary>
		public static void Delete(long ehrAmendmentNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrAmendmentNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.DeleteRow<EhrAmendment>(ehrAmendmentNum);
				return;
			}
			string command= "DELETE FROM ehramendment WHERE EhrAmendmentNum = "+POut.Long(ehrAmendmentNum);
			Db.NonQ(command);
		}
	}
}