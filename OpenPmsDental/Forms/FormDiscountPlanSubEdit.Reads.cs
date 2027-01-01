// READS-TP (docs/port-notes/READS-TP.md, 2.7): the discount plan of a patient, opened with one answer of the OpenPMS API: the subscription, its plan and the patient's name. A new one asks nothing: whoever opens
// the window has the plan and the name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormDiscountPlanSubEdit {
		///<summary>Only with the area's saves: a save that writes the database looks at the patient's subscription first.</summary>
		public static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup) && InsuranceCalls.IsOn();
		///<summary>Last name, first name. For a new subscription: from whoever opens the window. Null: read here.</summary>
		public string? PatientName;

		private void Reads_Open() {
			long discountSubNum=DiscountPlanSubCur.DiscountSubNum;
			long discountPlanNumShown=DiscountPlanSubCur.DiscountPlanNum;
			ApiWindowRead.Open(this,LayoutManager,() => DiscountPlanSubReads.Get(discountSubNum),discountPlanSubWhole => {
				if(discountPlanSubWhole.DiscountPlan==null) {
					Reads_End(Lan.g(this,"Discount plan deleted by another user."));
					return;
				}
				if(discountPlanSubWhole.DiscountPlanSub.DiscountPlanNum!=discountPlanNumShown) {
					Reads_End(Lan.g(this,"Discount plan changed by another user."));
					return;
				}
				DiscountPlanSubCur=discountPlanSubWhole.DiscountPlanSub;
				_discountPlanSubRead=DiscountPlanSubCur.Copy();
				DiscountPlanCur=discountPlanSubWhole.DiscountPlan;
				PatientName=discountPlanSubWhole.PatientName;
				PatNum=DiscountPlanSubCur.PatNum;
				FillForm();
			},apiException => Reads_End(apiException.Status==404 ? Lan.g(this,"Discount plan removed by another user.")
				: Lan.g(this,"The discount plan cannot be opened now.")+"\r\n"+apiException.Message,isGone:apiException.Status==404));
		}

		///<summary>Whoever opened the window shows something that is not so any more.</summary>
		public bool IsChangedElsewhere { get; private set; }

		private void Reads_End(string message,bool isGone=true) {
			MessageBox.Show(this,message);
			IsChangedElsewhere=isGone;
			DialogResult=DialogResult.Cancel;
		}
	}
}
