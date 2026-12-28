using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormInsPayFix:FormODBase {
		public FormInsPayFix() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);

		}

		private void butRun_Click(object sender,EventArgs e) {
			List<ClaimPaySplit> listClaimPaySplits=Claims.GetInsPayNotAttachedForFixTool();
			if(listClaimPaySplits.Count==0) {
				MsgBox.Show(this,"There are currently no insurance payments that are not attached to an insurance check.");
				DialogResult=DialogResult.OK;//Close the window because there is nothing else to do
				return;
			}
			Cursor=Cursors.WaitCursor;
			string invalidClaimDate="";
			DateTime dateNow=MiscData.GetNowDateTime().Date;
			//CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, section 4.5): with the claims area served by the OpenPMS API, fixInsurancePayments makes
			//the payments; the window still names the future-dated claims it leaves, read as before.
			if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {
				int countCreated;
				try {
					countCreated=OpenPmsDentalBusiness.Api.ApiClaims.FixInsurancePayments();
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					Cursor=Cursors.Default;
					OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: Ins Pay Fix failed: "+ex.ToLogLine());
					MessageBox.Show(this,ex.Message);
					return;
				}
				invalidClaimDate=ClaimsAreaRouted.GetInsPayFixFutureDatedText(listClaimPaySplits,dateNow,x => Claims.GetClaim(x),
					PrefC.GetBool(PrefName.AllowFutureInsPayments) || PrefC.GetBool(PrefName.FutureTransDatesAllowed),Lan.g(this,"PatNum"));
				Cursor=Cursors.Default;
				ShowCreated(countCreated,invalidClaimDate);
				return;
			}
			int countMade=0;
			for(int i=0;i<listClaimPaySplits.Count;i++) {
				Claim claim=Claims.GetClaim(listClaimPaySplits[i].ClaimNum);
				if(claim==null) {
					continue;
				}
				if(claim.DateReceived.Date>dateNow && !PrefC.GetBool(PrefName.AllowFutureInsPayments) && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
					invalidClaimDate+="\r\n"+Lan.g(this,"PatNum")+" "+claim.PatNum+", "+claim.DateService.ToShortDateString();
					continue;
				}
				ClaimPayment claimPayment=new ClaimPayment();
				claimPayment.CheckDate=claim.DateReceived;
				claimPayment.CheckAmt=listClaimPaySplits[i].InsPayAmt;
				claimPayment.ClinicNum=claim.ClinicNum;
				claimPayment.CarrierName=listClaimPaySplits[i].Carrier;
				claimPayment.PayType=Defs.GetFirstForCategory(DefCat.InsurancePaymentType,isShort:true).DefNum;
				ClaimPayments.Insert(claimPayment);
				countMade++;
				List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(listClaimPaySplits[i].ClaimNum);
				for(int j=0;j<listClaimProcs.Count;j++) {
					if(listClaimProcs[j].ClaimPaymentNum!=0 || listClaimProcs[j].InsPayAmt==0) { //If claimpayment already attached to claimproc or ins didn't pay.
						continue; //Do not change
					}
					listClaimProcs[j].DateCP=claim.DateReceived;
					listClaimProcs[j].ClaimPaymentNum=claimPayment.ClaimPaymentNum;
					ClaimProcs.Update(listClaimProcs[j]);
				}
			}
			Cursor=Cursors.Default;
			ShowCreated(countMade,invalidClaimDate);
		}

		private void ShowCreated(int countCreated,string invalidClaimDate) {
			if(invalidClaimDate!="") {
				invalidClaimDate="\r\n"+Lan.g(this,"Cannot make future-dated insurance payments for these claims:")+invalidClaimDate;
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(Lan.g(this,"Insurance checks created:")+" "+countCreated+invalidClaimDate);
			msgBoxCopyPaste.ShowDialog();
			DialogResult=DialogResult.OK;//Close the window because there is nothing else to do
		}

	}
}