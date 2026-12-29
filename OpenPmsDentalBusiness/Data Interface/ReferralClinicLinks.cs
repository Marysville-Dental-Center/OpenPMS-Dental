using CodeBase;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class ReferralClinicLinks{
		#region Methods - Get
		public static List<ReferralClinicLink> GetAllForClinic(long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ReferralClinicLink>>(MethodBase.GetCurrentMethod(),clinicNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-SETUP
				return ApiRows.List(new ReferralClinicLinkFilter { ClinicNum=clinicNum });
			}
			string command="SELECT * FROM referralcliniclink WHERE ClinicNum="+POut.Long(clinicNum);
			return Crud.ReferralClinicLinkCrud.SelectMany(command);
		}

		public static List<ReferralClinicLink> GetAllForReferral(long referralNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ReferralClinicLink>>(MethodBase.GetCurrentMethod(),referralNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-SETUP
				return ApiRows.List(new ReferralClinicLinkFilter { ReferralNum=referralNum });
			}
			string command="SELECT * FROM referralcliniclink WHERE ReferralNum="+POut.Long(referralNum);
			return Crud.ReferralClinicLinkCrud.SelectMany(command);
		}

		///<summary>The referrals that are linked to clinics, but to none of these; without a clinic every one that is linked.</summary>
		public static List<long> GetReferralNumsOfOtherClinics(List<long> listClinicNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),listClinicNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-SETUP
				return ApiRows.List<ReferralClinicLink>().GroupBy(x => x.ReferralNum).Where(x => !x.Any(y => listClinicNums.Contains(y.ClinicNum))).Select(x => x.Key).ToList();
			}
			string having=listClinicNums.Count==0 ? "" : " HAVING SUM(ClinicNum IN("+string.Join(",",listClinicNums.Select(x => POut.Long(x)))+"))=0";
			string command="SELECT ReferralNum FROM referralcliniclink GROUP BY ReferralNum"+having;
			return Db.GetListLong(command);
		}
		#endregion Methods - Get

		#region Methods - Modify
		///<summary>The clinics to save for a referral edited with the clinic picker: those selected, and the referral's existing clinics that the picker
		///does not offer this user (hidden, or not theirs), which the user could neither see nor clear. Clinic 0 (Unassigned) is no clinic.</summary>
		public static List<long> GetClinicNumsToSave(List<long> listClinicNumsSelected,List<long> listClinicNumsOffered,List<long> listClinicNumsExisting) {
			Meth.NoCheckMiddleTierRole();
			return listClinicNumsSelected
				.Union(listClinicNumsExisting.Where(x => !listClinicNumsOffered.Contains(x)))
				.Where(x => x!=0).ToList();
		}

		///<summary>Creates new referral links for the clinics passed in. Optionally delete all existing links for the referral passed in; then an empty
		///list leaves the referral with no clinic.</summary>
		public static void InsertClinicLinksForReferral(long referralNum,List<long> listClinicNums,bool doDeleteOldLinks=false) {
			listClinicNums=listClinicNums??new List<long>();
			if(listClinicNums.Count==0 && !doDeleteOldLinks) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),referralNum,listClinicNums,doDeleteOldLinks);
				return;
			}
			Api.PatientsArea.PatientCalls.CheckDirect("A referral's clinics");//MA-ROUTE-PAT
			if(doDeleteOldLinks) {
				string command="DELETE FROM referralcliniclink WHERE ReferralNum="+POut.Long(referralNum);
				Db.NonQ(command);
			}
			listClinicNums.RemoveAll(x => x==0);
			List<ReferralClinicLink> listRefClinicLinks=listClinicNums.Select(x => new ReferralClinicLink(){ClinicNum=x,ReferralNum=referralNum}).ToList();
			Crud.ReferralClinicLinkCrud.InsertMany(listRefClinicLinks);
		}

		///<summary></summary>
		//public static long Insert(ReferralClinicLink referralLink) {
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
		//		referralLink.ReferralLinkNum=Meth.GetLong(MethodBase.GetCurrentMethod(),referralLink);
		//		return referralLink.ReferralLinkNum;
		//	}
		//	return Crud.ReferralClinicLinkCrud.Insert(referralLink);
		//}

		/////<summary></summary>
		//public static void Update(ReferralClinicLink referralClinicLink){
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
		//		Meth.GetVoid(MethodBase.GetCurrentMethod(),referralClinicLink);
		//		return;
		//	}
		//	Crud.ReferralClinicLinkCrud.Update(referralClinicLink);
		//}

		/////<summary></summary>
		//public static void Delete(long referralClinicLinkNum) {
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
		//		Meth.GetVoid(MethodBase.GetCurrentMethod(),referralClinicLinkNum);
		//		return;
		//	}
		//	Crud.ReferralClinicLinkCrud.Delete(referralClinicLinkNum);
		//}

		/////<summary></summary>
		//public static void DeleteAllForReferral(List<long> listReferralClinicLinkNums) {
		//	if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
		//		Meth.GetVoid(MethodBase.GetCurrentMethod(),listReferralClinicLinkNums);
		//		return;
		//	}
		//	Crud.ReferralClinicLinkCrud.DeleteMany(listReferralClinicLinkNums);
		//}
		#endregion Methods - Modify
	}
}