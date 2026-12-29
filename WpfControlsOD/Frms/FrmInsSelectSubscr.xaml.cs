using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using WpfControls.UI;

namespace OpenPmsDental {
	/// <summary>For a given subscriber, this list all their plans.  User then selects one plan from the list or creates a blank plan.</summary>
	public partial class FrmInsSelectSubscr : FrmODBase {
		private readonly List<SubscriberPlan> _listSubscriberPlans;
		private long _patNum;
		///<summary>When dialogResult=OK, this will contain the InsSubNum of the selected plan.  If this is 0, then user has selected the 'New' option.</summary>
		public long SelectedInsSubNum;

		///<summary>listSubscriberPlans: SubscriberPlans.Read. patNum: who gets the insurance.</summary>
		public FrmInsSelectSubscr(List<SubscriberPlan> listSubscriberPlans,long patNum)
		{
			InitializeComponent();
			_listSubscriberPlans=listSubscriberPlans;
			_patNum=patNum;
			Load+=FrmInsSelectSubscr_Load;
			MouseDoubleClick+=listPlans_DoubleClick;
			PreviewKeyDown+=FrmInsSelectSubscr_PreviewKeyDown;
		}

		private void FrmInsSelectSubscr_Load(object sender,EventArgs e) {
			Lang.F(this);
			for(int i=0;i<_listSubscriberPlans.Count;i++) {
				string str=_listSubscriberPlans[i].CarrierName;
				if(_listSubscriberPlans[i].GroupNum!="") {
					str+=Lans.g(this," group:")+_listSubscriberPlans[i].GroupNum;
				}
				if(_listSubscriberPlans[i].PatNumsCovered.Count==0) {
					str+=" "+Lans.g(this,"(not in use)");
				}
				listPlans.Items.Add(str);
			}
		}

		private void ChooseSelected() {
			SubscriberPlan subscriberPlan=_listSubscriberPlans[listPlans.SelectedIndex];
			if(subscriberPlan.PatNumsCovered.Contains(_patNum)) {
				MsgBox.Show(this,"This patient already has this plan attached.  If you would like to add a new plan for the same subscriber and insurance carrier, click new plan.");
				return;
			}
			if(subscriberPlan.IsPlanGone) {
				MsgBox.Show(this,"Insurance plan selected no longer exists.");
				return;
			}
			SelectedInsSubNum=subscriberPlan.InsSubNum;
			IsDialogOK=true;
		}

		private void listPlans_DoubleClick(object sender, MouseButtonEventArgs e) {
			if(listPlans.SelectedIndex==-1){
				return;
			}
			ChooseSelected();
		}

		private void butNew_Click(object sender, System.EventArgs e) {
			SelectedInsSubNum=0;
			IsDialogOK=true;
		}

		private void FrmInsSelectSubscr_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(listPlans.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a plan first.");
				return;
			}
			ChooseSelected();
		}

	}
}