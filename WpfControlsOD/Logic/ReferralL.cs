using System;
using OpenPmsDentalBusiness;
using CodeBase;
using OpenPmsDental;

namespace WpfControls {
	public class ReferralL {

		///<summary>Attemmpts to get a referral.
		///Returns null and shows a MsgBox if there was an error.</summary>
		public static Referral GetReferral(long referralNum,bool isMsgShown=true) {
			Referral referral=null;
			try{
				referral=Referrals.GetReferral(referralNum);
			}
			catch(ApplicationException appEx){ 
				appEx.DoNothing();
				if(isMsgShown){
					MsgBox.Show("Referrals","Could not retrieve referral. Please run Database Maintenance or call support.");
				}
			}
			return referral;
		}

		///<summary>For a box whose referral is stored again with Save. Null for one that is not in the list. False when the list cannot be read now: the referral has its number then and nothing else, so that Save
		///leaves what is stored.</summary>
		public static bool TryGetToKeep(long referralNum,out Referral referral) {
			try {
				referral=Referrals.GetReferral(referralNum);
				return true;
			}
			catch(ApplicationException) {
				referral=null;
				return true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("The referral "+referralNum+" could not be looked up: "+ex.ToLogLine());
				referral=new Referral { ReferralNum=referralNum,LName="",FName="",MName="",Title="",NationalProvID="" };
				return false;
			}
		}
	}
}
