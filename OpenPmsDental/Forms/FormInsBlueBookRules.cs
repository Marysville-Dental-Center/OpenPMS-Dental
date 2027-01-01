using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using CodeBase;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;


namespace OpenPmsDental {
	public partial class FormInsBlueBookRules:FormODBase {
		///<summary>Stores the original state of all rules from the insbluebookrule table when we firts get them from the db.</summary>
		private List<InsBlueBookRule> _listInsBlueBookRules;
		///<summary>The settings and the rules as the window opened, for its save through the OpenPMS API.</summary>
		private JsonObject _bodyShown;

		public FormInsBlueBookRules() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormInsBlueBookRules_Load(object sender,EventArgs e) {
			//Get Data
			if(!InsuranceReadsL.TryRead(this,() => _listInsBlueBookRules=InsBlueBookRules.GetAll().OrderBy(x => x.ItemOrder).ToList())) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			_bodyShown=InsuranceListCalls.ToBody(InsuranceListCalls.GetBlueBookSettings(),_listInsBlueBookRules);
			//UCR Fee %
			textUcrFeePercent.Text=PrefC.GetInt(PrefName.InsBlueBookUcrFeePercent).ToString();
			//Check boxes
			checkEnableAnonFeeShare.Checked=false;
			if(PrefC.GetEnum<InsBlueBookAnonShareEnable>(PrefName.InsBlueBookAnonShareEnable)==InsBlueBookAnonShareEnable.On) {
				checkEnableAnonFeeShare.Checked=true;
			}
			checkUsePlanNumInHierarchy.Checked=PrefC.GetBool(PrefName.InsBlueBookUsePlanNumOverride);
			//List boxes
			listAllowedFeeMethod.Items.Clear();
			listAllowedFeeMethod.Items.AddEnums<InsBlueBookAllowedFeeMethod>();
			listAllowedFeeMethod.SelectedIndex=PrefC.GetInt(PrefName.InsBlueBookAllowedFeeMethod);
			listBlueBookFeature.Items.Clear();
			listBlueBookFeature.Items.AddEnums<AllowedFeeSchedsAutomate>();
			listBlueBookFeature.SelectedIndex=PrefC.GetInt(PrefName.AllowedFeeSchedsAutomate);
			//Grid
			FillRulesGrid();
		}

		private void FillRulesGrid() {
			FillRulesGridColumns();
			FillRulesGridRows();
		}

		private void FillRulesGridColumns() {
			gridInsBlueBookRules.BeginUpdate();
			gridInsBlueBookRules.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"RuleType"),0);
			col.IsWidthDynamic=true;
			gridInsBlueBookRules.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Matching"),130);
			gridInsBlueBookRules.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"LimitType"),70,HorizontalAlignment.Center);
			gridInsBlueBookRules.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"LimitValue"),70,HorizontalAlignment.Center);
			gridInsBlueBookRules.Columns.Add(col);
			gridInsBlueBookRules.EndUpdate();
		}

		private void FillRulesGridRows() {
			gridInsBlueBookRules.BeginUpdate();
			gridInsBlueBookRules.ListGridRows.Clear();
			for(int i=0;i<_listInsBlueBookRules.Count;i++) {
				InsBlueBookRule insBlueBookRule=_listInsBlueBookRules[i].Copy();
				GridRow row=new GridRow();
				FillRuleGridRow(row,insBlueBookRule);
				gridInsBlueBookRules.ListGridRows.Add(row);
			}
			gridInsBlueBookRules.EndUpdate();
		}

		private void FillRuleGridRow(GridRow row,InsBlueBookRule insBlueBookRule) {
			row.Cells.Clear();
			if(InsBlueBookRules.IsDateLimitedType(insBlueBookRule)) {
				string ruleTypeCell="*Allowed fees from received claims";
				if(!checkUsePlanNumInHierarchy.Checked && insBlueBookRule.RuleType==InsBlueBookRuleType.InsurancePlan) {
					ruleTypeCell="Disabled";
				}
				row.Cells.Add(ruleTypeCell);
				row.Cells.Add(ODPrimitiveExtensions.GetDescription(insBlueBookRule.RuleType));
			}
			else if(insBlueBookRule.RuleType==InsBlueBookRuleType.ManualBlueBookSchedule) {
				row.Cells.Add("Manual blue book fee schedule");
				row.Cells.Add("Insurance Plan");
			}
			else if(insBlueBookRule.RuleType==InsBlueBookRuleType.ProviderFee) {
				row.Cells.Add("Standard provider fee");
				row.Cells.Add("All");
			}
			row.Cells.Add(insBlueBookRule.LimitType.ToString());
			row.Cells.Add(insBlueBookRule.LimitValue.ToString());
			row.Tag=insBlueBookRule;
		}

		private void listBlueBookFeature_SelectedIndexChanged(object sender,EventArgs e) {
			if(listBlueBookFeature.GetSelected<AllowedFeeSchedsAutomate>()==AllowedFeeSchedsAutomate.BlueBook) {
				groupBlueBookSettings.Enabled=true;
				return;
			}
			groupBlueBookSettings.Enabled=false;
			checkEnableAnonFeeShare.Checked=false;
		}

		private void GridInsBlueBookRules_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			InsBlueBookRule insBlueBookRule=(InsBlueBookRule)gridInsBlueBookRules.ListGridRows[e.Row].Tag;
			if(insBlueBookRule.RuleType==InsBlueBookRuleType.ManualBlueBookSchedule || insBlueBookRule.RuleType==InsBlueBookRuleType.ProviderFee) {
				MsgBox.Show(this,"The rules "+ODPrimitiveExtensions.GetDescription(InsBlueBookRuleType.ManualBlueBookSchedule)+" and "
					+ODPrimitiveExtensions.GetDescription(InsBlueBookRuleType.ProviderFee)+" cannot be edited.");
				return;
			}
			using FormInsBlueBookRuleEdit formInsBlueBookRuleEdit=new FormInsBlueBookRuleEdit(insBlueBookRule);
			formInsBlueBookRuleEdit.ShowDialog();
			insBlueBookRule=formInsBlueBookRuleEdit.GetInsBlueBookRuleCur();
			gridInsBlueBookRules.BeginUpdate();
			FillRuleGridRow(gridInsBlueBookRules.ListGridRows[e.Row],insBlueBookRule);
			gridInsBlueBookRules.EndUpdate();

		}

		private void checkUsePlanNumInHierarchy_Click(object sender,EventArgs e) {
			for(int i=0;i<gridInsBlueBookRules.ListGridRows.Count;i++) {
				GridRow row=gridInsBlueBookRules.ListGridRows[i];
				InsBlueBookRule insBlueBookRule=(InsBlueBookRule)row.Tag;
				if(insBlueBookRule.RuleType==InsBlueBookRuleType.InsurancePlan) {
					gridInsBlueBookRules.BeginUpdate();
					FillRuleGridRow(row,(InsBlueBookRule)row.Tag);
					gridInsBlueBookRules.EndUpdate();
					return;
				}
			}
		}

		private void ButUp_Click(object sender,EventArgs e) {
			MoveSelectedRuleInGrid(true);
		}
	

		private void ButDown_Click(object sender,EventArgs e) {
			MoveSelectedRuleInGrid(false);
		}

		private void MoveSelectedRuleInGrid(bool isMovingUp) {
			int indexSelected=gridInsBlueBookRules.GetSelectedIndex();
			if(indexSelected==-1) {
				MsgBox.Show(this,"Please select a rule first.");
				return;
			}
			int indexToSwap=indexSelected+1;
			if(isMovingUp) {
				indexToSwap=indexSelected-1;
			}
			if(!gridInsBlueBookRules.SwapRows(indexSelected,indexToSwap)) {
				return;
			}
			gridInsBlueBookRules.SetSelected(indexToSwap,true);
		}

		private InsBlueBookAnonShareEnable GetAnonShareEnable() {
			if(checkEnableAnonFeeShare.Checked) {
				return InsBlueBookAnonShareEnable.On;
			}
			if(listBlueBookFeature.GetSelected<AllowedFeeSchedsAutomate>()==AllowedFeeSchedsAutomate.BlueBook) {
				//The box is not checked, and blue book is selected, so we set the preference so that they don't get prompted to turn it on again.
				return InsBlueBookAnonShareEnable.OffNoPrompt;
			}
			//The box is not checked and they are selecting a setting other than the blue book feature.
			//Sharing is turned off but if blue book is turned on again, they may be prompted to turn this pref on.
			return InsBlueBookAnonShareEnable.Off;
		}

		///<summary>MA-ROUTE-INS: the settings, the rules in their order and, when the user agrees, the missing out of network fee schedules, in one request. False when it
		///was refused, which was shown.</summary>
		private bool SaveRouted() {
			BlueBookSettings blueBookSettings=new BlueBookSettings { AllowedFeeSchedsAutomate=(AllowedFeeSchedsAutomate)listBlueBookFeature.SelectedIndex,
				UcrFeePercent=PIn.Int(textUcrFeePercent.Text,false),IsPlanNumUsed=checkUsePlanNumInHierarchy.Checked,AllowedFeeMethod=listAllowedFeeMethod.SelectedIndex,
				AnonShareEnable=GetAnonShareEnable() };
			blueBookSettings.IsGenerating=blueBookSettings.AllowedFeeSchedsAutomate==AllowedFeeSchedsAutomate.LegacyBlueBook && AskGenerate();
			List<InsBlueBookRule> listInsBlueBookRules=new List<InsBlueBookRule>();
			for(int i=0;i<gridInsBlueBookRules.ListGridRows.Count;i++) {
				listInsBlueBookRules.Add((InsBlueBookRule)gridInsBlueBookRules.ListGridRows[i].Tag);
			}
			long countPlans=0;
			Cursor=Cursors.WaitCursor;
			bool isSaved=InsuranceL.TrySave(() => ChangedElsewhereL.Save(this,
				() => countPlans=InsuranceListCalls.SaveBlueBook(this,blueBookSettings,listInsBlueBookRules,_bodyShown,InsuranceListCalls.ReadBlueBook),GetTextOfStored));
			Cursor=Cursors.Default;
			if(!isSaved) {
				return false;
			}
			if(blueBookSettings.IsGenerating) {
				MessageBox.Show(Lan.g(this,"Done.  Allowed fee schedules added: ")+countPlans.ToString());
			}
			DataValid.SetInvalidNoSignal(InvalidType.Prefs,InvalidType.FeeScheds);
			return true;
		}

		///<summary>What somebody else has stored, in this window's words.</summary>
		private static string GetTextOfStored(string name,JsonNode value) {
			switch(name) {
				case nameof(SaveInsBlueBookRulesRequest.InsBlueBookUcrFeePercent):
					return value.ToJsonString();
				case nameof(SaveInsBlueBookRulesRequest.AllowedFeeSchedsAutomate):
					return ((AllowedFeeSchedsAutomate)Enum.Parse(typeof(AllowedFeeSchedsAutomate),(string)value)).GetDescription();
				case nameof(SaveInsBlueBookRulesRequest.InsBlueBookAllowedFeeMethod):
					return ((InsBlueBookAllowedFeeMethod)(int)value).GetDescription();
				case nameof(SaveInsBlueBookRulesRequest.InsBlueBookAnonShareEnable):
					return Lans.g("ChangedElsewhere",(string)value==InsBlueBookAnonShareEnable.On.ToString() ? "Yes" : "No");
			}
			return null;
		}

		private bool AskGenerate() {
			return MsgBox.Show(this,MsgBoxButtons.OKCancel,"Allowed fee schedules will now be set up for all insurance plans that do not already have one." +
				"\r\nThe name of each fee schedule will exactly match the name of the carrier." +
				"\r\nOnce created, allowed fee schedules can be easily managed from the fee schedules window.\r\nContinue?");
		}

		///<summary>Updates prefs and cache as needed.</summary>
		private void UpdatePrefs() {
			InsBlueBookAnonShareEnable insBlueBookAnonShareEnable=GetAnonShareEnable();
			bool changed=false;
			changed|=Prefs.UpdateInt(PrefName.InsBlueBookAnonShareEnable,(int)insBlueBookAnonShareEnable);
			changed|=Prefs.UpdateBool(PrefName.InsBlueBookUsePlanNumOverride,checkUsePlanNumInHierarchy.Checked);
			changed|=Prefs.UpdateInt(PrefName.InsBlueBookAllowedFeeMethod,listAllowedFeeMethod.SelectedIndex);
			changed|=Prefs.UpdateInt(PrefName.AllowedFeeSchedsAutomate,listBlueBookFeature.SelectedIndex);
			changed|=Prefs.UpdateInt(PrefName.InsBlueBookUcrFeePercent,PIn.Int(textUcrFeePercent.Text,false));
			if(changed) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
		}

		///<summary>As of now, the old and new rule lists should always have one of each rule type because the type is not editable by the user and rules never get added or deleted.</summary>
		private void UpdateRules() {
			for(int i=0;i<gridInsBlueBookRules.ListGridRows.Count;i++) {
				InsBlueBookRule insBlueBookRule=(InsBlueBookRule)gridInsBlueBookRules.ListGridRows[i].Tag;
				insBlueBookRule.ItemOrder=i;
				InsBlueBookRule insBlueBookRuleOld=_listInsBlueBookRules.FirstOrDefault(x => x.InsBlueBookRuleNum==insBlueBookRule.InsBlueBookRuleNum);
				InsBlueBookRules.Update(insBlueBookRule,insBlueBookRuleOld);
			}
		}

		///<summary>Creates Out of Network fee schedules for insurance plans when the Legacy Blue Book feature is turned on.<summary>
		private void GenerateAllowedFeeSchedules() {
			if(!AskGenerate()) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			long schedsAdded=InsPlans.GenerateAllowedFeeSchedules();
			Cursor=Cursors.Default;
			MessageBox.Show(Lan.g(this,"Done.  Allowed fee schedules added: ")+schedsAdded.ToString());
			DataValid.SetInvalid(InvalidType.FeeScheds);
		}

		private void ButSave_Click(object sender,EventArgs e) {
			if(!textUcrFeePercent.IsValid() || textUcrFeePercent.Text=="") {
				MsgBox.Show(this,"Please enter a Standard Provider Fee Percent between 0 and 100.");
				return;
			}
			if(listBlueBookFeature.GetSelected<AllowedFeeSchedsAutomate>()==AllowedFeeSchedsAutomate.LegacyBlueBook && !InsuranceCalls.IsOn()) {
				GenerateAllowedFeeSchedules();
			}
			if(listBlueBookFeature.GetSelected<AllowedFeeSchedsAutomate>()==AllowedFeeSchedsAutomate.BlueBook
				&& checkEnableAnonFeeShare.Checked==false
				&& PrefC.GetEnum<InsBlueBookAnonShareEnable>(PrefName.InsBlueBookAnonShareEnable)==InsBlueBookAnonShareEnable.Off)
			{
				checkEnableAnonFeeShare.Checked=MsgBox.Show(this,MsgBoxButtons.YesNo,
					"Would you like to anonymously share insurance payment data to help us improve the Blue Book feature?");
			}
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				if(SaveRouted()) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			UpdatePrefs();
			UpdateRules();
			DialogResult=DialogResult.OK;
		}

	}
}