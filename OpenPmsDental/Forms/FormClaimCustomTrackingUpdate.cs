using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormClaimCustomTrackingUpdate:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		/// <summary>List of claims selected from outstanding claim report</summary>
		private List<Claim> _listClaims;
		///<summary>When creating a new claimTracking this list contains 1 for every claim in _listClaims. Otherwise null</summary>
		public List<ClaimTracking> ListClaimTrackingsNew;

		///<summary>Used when creating a brand new claimcustomtracking.</summary>
		public FormClaimCustomTrackingUpdate(List<Claim> listClaims) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ClaimTracking>(textNotes,nameof(ClaimTracking.Note));
			Lan.F(this);
			_listClaims=listClaims;
			ListClaimTrackingsNew=new List<ClaimTracking>(new ClaimTracking[_listClaims.Count]);
		}

		///<summary>Used when creating a brand new claimcustomtracking.</summary>
		public FormClaimCustomTrackingUpdate(Claim claimCur,string noteText) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ClaimTracking>(textNotes,nameof(ClaimTracking.Note));
			Lan.F(this);
			_listClaims=new List<Claim>() {claimCur};
			ListClaimTrackingsNew=new List<ClaimTracking>(new ClaimTracking[_listClaims.Count]);//Default to list of nulls.
			textNotes.Text=noteText;
		}

		///<summary>Used for editing a ClaimTracking object from FormClaimEdit.</summary>
		public FormClaimCustomTrackingUpdate(Claim claimCur,ClaimTracking claimTracking) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ClaimTracking>(textNotes,nameof(ClaimTracking.Note));
			Lan.F(this);
			_listClaims=new List<Claim>() { claimCur };
			ListClaimTrackingsNew=new List<ClaimTracking>() { claimTracking };
		}

		private void FormClaimCustomTrackingUpdate_Load(object sender,EventArgs e) {
			if(!PrefC.GetBool(PrefName.ClaimTrackingStatusExcludesNone)) {
				//None is allowed as an option
				comboCustomTracking.Items.AddDefNone();
			}
			List<Def> listDefsClaimCustomTracking=Defs.GetDefsForCategory(DefCat.ClaimCustomTracking,true);
			comboCustomTracking.Items.AddDefs(listDefsClaimCustomTracking);
			ClaimTracking claimTracking=ListClaimTrackingsNew.FirstOrDefault();
			if(claimTracking!=null){//Creating a new ClaimTracking
				comboCustomTracking.SetSelectedDefNum(claimTracking.TrackingDefNum);
				//An existing ClaimTracking could still have a TrackingDefNum of 0='None'.
				//Even if the new pref blocks "None" from showing.
				//In that case, the setter above, will show "None", but selectedIndex will be -1,
				//preventing user from saving down below.
				textNotes.Text=claimTracking.Note;//a new entry keeps the note it was opened with: an ERA's remarks
			}
			FillComboErrorCode();
			SetTextErrorDesc();
		}

		private void FillComboErrorCode() {
			List<Def> listDefsErrorCodes=Defs.GetDefsForCategory(DefCat.ClaimErrorCode,true);
			comboErrorCode.Items.Clear();
			//Add "none" option.
			comboErrorCode.Items.AddDefNone();
			comboErrorCode.Items.AddDefs(listDefsErrorCodes);
			comboErrorCode.SetSelectedDefNum(ListClaimTrackingsNew.FirstOrDefault()?.TrackingErrorDefNum??0);
			if(listDefsErrorCodes.Count==0) {
				//if the list is empty, then disable the comboBox.
				comboErrorCode.Enabled=false;
			}
		}

		///<summary>Sets the read-only textbox with the description of the selected ClaimErrorCode.</summary>
		private void SetTextErrorDesc() {
			textErrorDesc.Text="";
			if(comboErrorCode.Enabled) {
				textErrorDesc.Text=Defs.GetValue(DefCat.ClaimErrorCode,comboErrorCode.GetSelectedDefNum());
			}
		}

		private void comboErrorCode_SelectionChangeCommitted(object sender,EventArgs e) {
			SetTextErrorDesc();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(comboCustomTracking.SelectedIndex==-1 && comboCustomTracking.GetSelectedDefNum()==0) {//a status that was hidden since stays
				//Defaults to -1 when editing and old ClaimTracking where TrackingDefNum is 0 ('None') and ClaimTrackingStatusExcludesNone is true.
				MsgBox.Show(this,"You must specify a Custom Track Status.");
				return;
			}
			if(PrefC.GetBool(PrefName.ClaimTrackingRequiresError) 
				&& comboErrorCode.SelectedIndex==-1 && comboErrorCode.GetSelectedDefNum()==0
				&& comboErrorCode.Enabled)
			{
				MsgBox.Show(this,"You must specify an error code."); //Do they have to specify an error code even if they set the status to None?
				return;
			}
			if(comboCustomTracking.GetSelectedDefNum()==0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Setting the status to none will disable filtering in the Outstanding Claims Report."
						+"  Do you wish to set the status of this claim to none?")) {
					return;
				}
			}
			long defNumErrorCode=comboErrorCode.GetSelectedDefNum();
			//CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, section 4.3): new entries through the OpenPMS API's updateClaimsCustomTracking when it
			//serves the claims area. CLAIMS-MOVE-7: an existing entry's edit through updateClaimTracking (its ETag from getClaimTracking), which sets
			//the claim's custom tracking with the entry's status as below (G24 of docs/specs/claims-move-program.md); the claim in memory as below.
			bool isServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			if(isServed && !ListClaimTrackingsNew.All(x => x==null)) {
				if(_listClaims.Count!=1 || ListClaimTrackingsNew[0]==null) {
					MsgBox.Show(this,"While the OpenPMS API serves claims, a tracking entry cannot be edited here yet. Add a new entry instead.");
					return;
				}
				try {
					ClaimsEditRouted.UpdateClaimTracking(ListClaimTrackingsNew[0],textNotes.Text,comboCustomTracking.GetSelectedDefNum(),defNumErrorCode,
						Security.CurUser.UserNum);
					_listClaims[0].CustomTracking=comboCustomTracking.GetSelectedDefNum();
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: updateClaimTracking failed: "+ex.ToLogLine());
					MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
					return;
				}
				DialogResult=DialogResult.OK;
				return;
			}
			if(isServed) {
				try {
					List<ClaimTracking> listClaimTrackings=ClaimsAreaRouted.UpdateClaimsCustomTracking(_listClaims,textNotes.Text,
						comboCustomTracking.GetSelectedDefNum(),defNumErrorCode);
					for(int i=0;i<listClaimTrackings.Count;i++) {
						ListClaimTrackingsNew[i]=listClaimTrackings[i];
					}
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: custom tracking failed: "+ex.ToLogLine());
					MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));//CLAIMS-MOVE-12 (F30): the API's words, with the program's detail
					return;
				}
				DialogResult=DialogResult.OK;
				return;
			}
			for(int i=0;i<_listClaims.Count;i++) { //when not called from FormRpOutstandingIns, this should only have one claim.
				Claim claimOld=_listClaims[i].Copy();
				_listClaims[i].CustomTracking=comboCustomTracking.GetSelectedDefNum();
				Claims.Update(_listClaims[i],claimOld);
				ClaimTracking claimTrackingCur=ListClaimTrackingsNew[i];
				if(claimTrackingCur==null) {
					claimTrackingCur=new ClaimTracking();
					claimTrackingCur.ClaimNum=_listClaims[i].ClaimNum;
				}
				claimTrackingCur.Note=textNotes.Text;
				claimTrackingCur.TrackingDefNum=comboCustomTracking.GetSelectedDefNum();
				claimTrackingCur.TrackingErrorDefNum=defNumErrorCode;
				claimTrackingCur.UserNum=Security.CurUser.UserNum;
				if(claimTrackingCur.ClaimTrackingNum==0) { //new claim tracking status.
					ClaimTrackings.Insert(claimTrackingCur);
				}
				else { //existing claim tracking status
					ClaimTrackings.Update(claimTrackingCur);
				}
				ListClaimTrackingsNew[i]=claimTrackingCur;//Update list.
			}
			DialogResult=DialogResult.OK;
		}

	}
}