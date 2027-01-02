using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormRecallTypeEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		public RecallType RecallTypeCur;
		///<summary>As the window read them, for its save.</summary>
		private RecallType _recallTypeOld;
		private List<RecallTrigger> _listRecallTriggersOld;
		private List<RecallTrigger> _listRecallTriggers;
		private Interval _intervalDefaultlOld;
		private int _countForType;
		private List<Def> _listDefsCur;
		private List<Def> _listDefsOld;

		///<summary></summary>
		public FormRecallTypeEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<RecallType>(textDescription,nameof(RecallType.Description));
			_textLimits.Set<RecallType>(textPattern,nameof(RecallType.TimePattern));
			Lan.F(this);
		}

		private void FormRecallTypeEdit_Load(object sender, System.EventArgs e) {
			//Half filled, Save would store an interval of 0 and no time pattern: a box that was never filled is no choice.
			if(!TaskSideWindows.TryRead(this,FillWindow)) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			_recallTypeOld=RecallTypeCur.Copy();
			textDescription.Text=RecallTypeCur.Description;
		 	_intervalDefaultlOld=RecallTypeCur.DefaultInterval;
			comboSpecial.Items.Add(Lan.g(this,"none"));
			comboSpecial.Items.Add(Lan.g(this,"Prophy"));
			comboSpecial.Items.Add(Lan.g(this,"ChildProphy"));
			comboSpecial.Items.Add(Lan.g(this,"Perio"));
			SetSpecialIdx();
			_countForType=Recalls.GetCountForType(RecallTypeCur.RecallTypeNum);
			_listRecallTriggers=RecallTriggers.GetForType(RecallTypeCur.RecallTypeNum);//works if 0, too.
			_listRecallTriggersOld=_listRecallTriggers.ToList();
			SetSpecialText();
			FillTriggers();
			if(PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)==RecallTypeCur.RecallTypeNum){
				textRecallAgeAdult.Text=PrefC.GetInt(PrefName.RecallAgeAdult).ToString();
			}
			textYears.Text=RecallTypeCur.DefaultInterval.Years.ToString();
			textMonths.Text=RecallTypeCur.DefaultInterval.Months.ToString();
			textWeeks.Text=RecallTypeCur.DefaultInterval.Weeks.ToString();
			textDays.Text=RecallTypeCur.DefaultInterval.Days.ToString();
			textPattern.Text=RecallTypeCur.TimePattern;
			checkAppendToSpecial.Checked=RecallTypeCur.AppendToSpecial;
			_listDefsOld=Defs.GetDefsByDefLinkFKey(DefCat.BlockoutTypes,RecallTypeCur.RecallTypeNum,DefLinkType.RecallType);
			_listDefsCur=ListTools.DeepCopy<Def,Def>(_listDefsOld);
			FillProcs();
			FillBlockoutTypeValues();
		}

		private void SetSpecialIdx() {
			comboSpecial.SelectedIndex=0;
			if(PrefC.GetLong(PrefName.RecallTypeSpecialProphy)==RecallTypeCur.RecallTypeNum){
				comboSpecial.SelectedIndex=1;
				return;
			}
			if(PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)==RecallTypeCur.RecallTypeNum){
				comboSpecial.SelectedIndex=2;
				return;
			}
			if(PrefC.GetLong(PrefName.RecallTypeSpecialPerio)==RecallTypeCur.RecallTypeNum){
				comboSpecial.SelectedIndex=3;
			}
		}

		private void comboSpecial_SelectionChangeCommitted(object sender,EventArgs e) {
			if(_countForType>0){
				MessageBox.Show(Lan.g(this,"Cannot change Special Type. Patients using this recall type: ") + _countForType.ToString());
				SetSpecialIdx();//sets back to what it was when form opened
				return;
			}
			//cannot change a special type to one that is already in set for another recall type if that recall type is in use by patients
			long recallTypeNumPrev=0;
			switch(comboSpecial.SelectedIndex) {
				case 1:
					recallTypeNumPrev=PrefC.GetLong(PrefName.RecallTypeSpecialProphy);
					break;
				case 2:
					recallTypeNumPrev=PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy);
					break;
				case 3:
					recallTypeNumPrev=PrefC.GetLong(PrefName.RecallTypeSpecialPerio);
					break;
			}
			int countForTypePrev=0;
			if(recallTypeNumPrev>0) {
				countForTypePrev=Recalls.GetCountForType(recallTypeNumPrev);
			}
			if(countForTypePrev>0) {
				MessageBox.Show(Lan.g(this,"Cannot change Special Type to one that is set for another recall type and in use by patients.  "
					+"Patients using the other recall type: ")+countForTypePrev.ToString());
				SetSpecialIdx();//sets back to what it was when form opened
				return;
			}
			SetSpecialText();
		}

		private void SetSpecialText(){
			if(comboSpecial.SelectedIndex==0){
				labelSpecial.Text="";
				listTriggers.Visible=true;
				labelTriggers.Visible=true;
				labelTriggerDisable.Visible=true;
				butAddTrigger.Visible=true;
				butRemoveTrigger.Visible=true;
				groupInterval.Visible=true;
				groupAgeLimit.Visible=false;
				return;
			}
			if(comboSpecial.SelectedIndex==1){//prophy
				labelSpecial.Text="Should include triggers for ChildProphy.";
				listTriggers.Visible=true;
				labelTriggers.Visible=true;
				labelTriggerDisable.Visible=true;
				butAddTrigger.Visible=true;
				butRemoveTrigger.Visible=true;
				groupInterval.Visible=true;
				groupAgeLimit.Visible=false;
				return;
			}
			if(comboSpecial.SelectedIndex==2){//childProphy
				labelSpecial.Text="";//the description is now inside a special group box.
				listTriggers.Visible=false;
				labelTriggers.Visible=false;
				labelTriggerDisable.Visible=false;
				butAddTrigger.Visible=false;
				butRemoveTrigger.Visible=false;
				groupInterval.Visible=false;
				groupAgeLimit.Visible=true;
				return;
			}
			if(comboSpecial.SelectedIndex==3){//Perio
				labelSpecial.Text="Should include triggers.";
				listTriggers.Visible=true;
				labelTriggers.Visible=true;
				labelTriggerDisable.Visible=true;
				butAddTrigger.Visible=true;
				butRemoveTrigger.Visible=true;
				groupInterval.Visible=true;
				groupAgeLimit.Visible=false;
			}
		}

		private void FillTriggers(){
			listTriggers.Items.Clear();
			if(_listRecallTriggers.Count==0 || comboSpecial.SelectedIndex==2) {//child prophy special type has no triggers, triggers from Prophy type are used
				return;
			}
			string str;
			for(int i=0;i<_listRecallTriggers.Count;i++){
				str=GetCodeShown(_listRecallTriggers[i].CodeNum);
				str+="- "+ProcedureCodes.GetLaymanTerm(_listRecallTriggers[i].CodeNum);
				listTriggers.Items.Add(str);
			}
		}

		private void butAddTrigger_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.CanAllowMultipleSelections=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK){
				return;
			}
			//RecallTypeNum handled during save.
			_listRecallTriggers.AddRange(formProcCodes.ListProcedureCodesSelected.Select(x => new RecallTrigger { CodeNum=x.CodeNum }));//CODES-SEVERAL: several at once
			FillTriggers();
		}

		private void butRemoveTrigger_Click(object sender,EventArgs e) {
			if(listTriggers.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a trigger code first.");
				return;
			}
			_listRecallTriggers.RemoveAt(listTriggers.SelectedIndex);
			FillTriggers();
		}

		///<summary>The code of a trigger; "(missing code)" for one that is gone from the procedure codes, so that the window opens and the trigger can be taken away.</summary>
		internal static string GetCodeShown(long codeNum) {
			string procCode=ProcedureCodes.GetStringProcCode(codeNum,doThrowIfMissing:false);
			return procCode=="" ? Lans.g("FormRecallTypeEdit","(missing code)") : procCode;
		}

		private void FillProcs(){
			listProcs.Items.Clear();
			if(RecallTypeCur.Procedures==null || RecallTypeCur.Procedures==""){
				return;
			}
			string[] stringArrayProcs=RecallTypeCur.Procedures.Split(',');
			string str;
			for(int i=0;i<stringArrayProcs.Length;i++){
				str=stringArrayProcs[i];
				str+="- "+ProcedureCodes.GetLaymanTerm(ProcedureCodes.GetProcCode(str).CodeNum);
				listProcs.Items.Add(str);
			}
		}

		private void butAddProc_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.CanAllowMultipleSelections=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK){
				return;
			}
			string procedures=string.Join(",",formProcCodes.ListProcedureCodesSelected.Select(x => x.ProcCode));//CODES-SEVERAL: several at once
			if(!String.IsNullOrEmpty(RecallTypeCur.Procedures)){
				procedures=RecallTypeCur.Procedures+","+procedures;
			}
			if(TextLimits.IsTooLong<RecallType>(procedures,nameof(RecallType.Procedures),Lan.g(this,"Procedures"))) {
				return;//none of them, rather than a list that Save would refuse
			}
			RecallTypeCur.Procedures=procedures;
			FillProcs();
		}

		private void butRemoveProc_Click(object sender,EventArgs e) {
			if(listProcs.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a procedure first.");
				return;
			}
			string[] stringArrayProcs=RecallTypeCur.Procedures.Split(',');
			List<string> listRecallProcs=new List<string>(stringArrayProcs);
			listRecallProcs.RemoveAt(listProcs.SelectedIndex);
			RecallTypeCur.Procedures="";
			for(int i=0;i<listRecallProcs.Count;i++){
				if(i>0){
					RecallTypeCur.Procedures+=",";
				}
				RecallTypeCur.Procedures+=listRecallProcs[i];
			}
			FillProcs();
		}
		
		private void FillBlockoutTypeValues() {
			textRestrictToBlockouts.Clear();
			textRestrictToBlockouts.Text=string.Join(",",_listDefsCur.Select(x => x.ItemName+(x.IsHidden ? " "+Lan.g("Defs","(hidden)") : "")));//one that was hidden since stays
		}

		private void butSelectBlockouts_Click(object sender,EventArgs e) {
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.BlockoutTypes,_listDefsCur);
			formDefinitionPicker.IsMultiSelectionMode=true;
			formDefinitionPicker.ShowDialog();
			if(formDefinitionPicker.DialogResult!=DialogResult.OK) {
				return;
			}
			_listDefsCur=ListTools.DeepCopy<Def,Def>(formDefinitionPicker.ListDefsSelected);
			FillBlockoutTypeValues();
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			//Before deleting the actual type, we would need to check special types.
			/*if(RecallCur.IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,true,"Delete this RecallType?")) {
				return;
			}
			try{
				Pharmacies.DeleteObject(PharmCur.PharmacyNum);
				DialogResult=DialogResult.OK;
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
			}*/
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			if(listTriggers.Items.Count>0) {
				MsgBox.Show(this,"All triggers must first be deleted.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Are you absolutely sure you want to delete all recalls of this type?")) {
				return;
			}
			try {
				Recalls.DeleteAllOfType(RecallTypeCur.RecallTypeNum,_recallTypeOld);//SP-RECALL: through the OpenPMS API, which writes the security log entry
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			_countForType=Recalls.GetCountForType(RecallTypeCur.RecallTypeNum);
			MsgBox.Show(this,"Done.");

		}

		///<summary>What somebody else stored meanwhile as the type's interval, in this window's words.</summary>
		private static string GetTextOfStored(string name,System.Text.Json.Nodes.JsonNode value) {
			if(name!=nameof(RecallType.DefaultInterval)) {
				return null;
			}
			return new Interval((int)value["Days"],(int)value["Weeks"],(int)value["Months"],(int)value["Years"]).ToString();
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Description cannot be blank.");
				return;
			}
			for(int i=0;i<textPattern.Text.Length;i++) {
				if(textPattern.Text[i]!='/' && textPattern.Text[i]!='X') {
					MsgBox.Show(this,"Time Pattern may only contain '/' and 'X'.  Please fix to continue.");
					return;
				}
			}
			if(!textYears.IsValid()
				|| !textMonths.IsValid()
				|| !textWeeks.IsValid()
				|| !textDays.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			//if(RecallTypes.List comboSpecial.SelectedIndex
			/*
			if(listTriggers.Items.Count==0 && comboSpecial.SelectedIndex!=2) {//except child prophy
				if(!MsgBox.Show(this,true,"Warning! clearing all triggers for a recall type will cause all patient recalls of that type to be deleted, even those with notes.  Continue anyway?")){
					return;
				}
			}*/
			if(TextLimits.IsTooLong<RecallType>(RecallTypeCur.Procedures,nameof(RecallType.Procedures),Lan.g(this,"Procedures"))) {
				return;//a code cut short would be another code
			}
			bool hasChanged=false;
			if(comboSpecial.SelectedIndex==2) {//childProphy
				if(!textRecallAgeAdult.IsValid()) {
					MsgBox.Show(this,"Please fix data entry errors first.");
					return;
				}
				if(!PrefsL.IsOn() && Prefs.UpdateInt(PrefName.RecallAgeAdult,PIn.Int(textRecallAgeAdult.Text))) {//MA-ROUTE-PREFS: with the special types below
					hasChanged=true;
				}
				_listRecallTriggers.Clear();//triggers for child prophy special type are handled by the prophy special type
			}
			else {//for child prophy, interval will default to 0, since this special type uses the Prophy default interval
				Interval interval=new Interval(
					PIn.Int(textDays.Text),
					PIn.Int(textWeeks.Text),
					PIn.Int(textMonths.Text),
					PIn.Int(textYears.Text));
				RecallTypeCur.DefaultInterval=interval;
			}
			RecallTypeCur.Description=textDescription.Text;
			RecallTypeCur.TimePattern=textPattern.Text;
			RecallTypeCur.AppendToSpecial=checkAppendToSpecial.Checked;
			if(listProcs.Items.Count==0){
				RecallTypeCur.Procedures="";
			}
			//otherwise, already taken care of.i
			//SP-RECALL: the type and its triggers through the OpenPMS API, which writes the security log entries and the refresh signal.
			if(RecallTypeCur.IsNew) {
				try {
					RecallTypes.Insert(RecallTypeCur);
				}
				catch(Exception ex){
					MessageBox.Show(ex.Message);
					return;
				}
				//It is stored: Save pressed again, after something below was refused, changes this one and makes no second one.
				RecallTypeCur.IsNew=false;
				_recallTypeOld=RecallTypeCur.Copy();
				_intervalDefaultlOld=RecallTypeCur.DefaultInterval;
			}
			else {
				try {
					if(!ChangedElsewhereL.TrySave(this,() => RecallTypes.Update(RecallTypeCur,_recallTypeOld),GetTextOfStored)) {
						return;
					}
				}
				catch(Exception ex){
					MessageBox.Show(ex.Message);
					return;
				}
			}
			try {
				RecallTriggers.SetForType(RecallTypeCur.RecallTypeNum,_listRecallTriggers,_listRecallTriggersOld);
				_listRecallTriggersOld=_listRecallTriggers.ToList();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			//The combo for special type is allowed to be changed by user.  But since the field is in the pref table instead of in the RecallType table, there's extra work involved in saving the selection.
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				if(PrefsL.IsOn() && comboSpecial.SelectedIndex==2 && Prefs.UpdateInt(PrefName.RecallAgeAdult,PIn.Int(textRecallAgeAdult.Text))) {
					hasChanged=true;
				}
				if(comboSpecial.SelectedIndex==0){//none:  If this recall type is now not any special type
					if(PrefC.GetLong(PrefName.RecallTypeSpecialProphy)==RecallTypeCur.RecallTypeNum){//and it used to be the special prophy type
						Prefs.UpdateLong(PrefName.RecallTypeSpecialProphy,0);
						hasChanged=true;
					}
					if(PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialChildProphy,0);
						hasChanged=true;
					}
					if(PrefC.GetLong(PrefName.RecallTypeSpecialPerio)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialPerio,0);
						hasChanged=true;
					}
				}
				else if(comboSpecial.SelectedIndex==1){//Prophy: If this recall type is now the prophy type.
					if(Prefs.UpdateLong(PrefName.RecallTypeSpecialProphy,RecallTypeCur.RecallTypeNum)){//and it was already the prophy type
						hasChanged=true;
					}
					if(PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)==RecallTypeCur.RecallTypeNum){//but it used to be the childprophy type.
						Prefs.UpdateLong(PrefName.RecallTypeSpecialChildProphy,0);
						hasChanged=true;
					}
					if(PrefC.GetLong(PrefName.RecallTypeSpecialPerio)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialPerio,0);
						hasChanged=true;
					}
				}
				else if(comboSpecial.SelectedIndex==2){//ChildProphy
					if(PrefC.GetLong(PrefName.RecallTypeSpecialProphy)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialProphy,0);
						hasChanged=true;
					}
					if(Prefs.UpdateLong(PrefName.RecallTypeSpecialChildProphy,RecallTypeCur.RecallTypeNum)){
						hasChanged=true;
					}
					if(PrefC.GetLong(PrefName.RecallTypeSpecialPerio)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialPerio,0);
						hasChanged=true;
					}
				}
				else if(comboSpecial.SelectedIndex==3){//Perio
					if(PrefC.GetLong(PrefName.RecallTypeSpecialProphy)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialProphy,0);
						hasChanged=true;
					}
					if(PrefC.GetLong(PrefName.RecallTypeSpecialChildProphy)==RecallTypeCur.RecallTypeNum){
						Prefs.UpdateLong(PrefName.RecallTypeSpecialChildProphy,0);
						hasChanged=true;
					}
					if(Prefs.UpdateLong(PrefName.RecallTypeSpecialPerio,RecallTypeCur.RecallTypeNum)){
						hasChanged=true;
					}
				}
			})) {
				return;//the recall type itself is saved
			}
			DataValid.SetInvalid(InvalidType.RecallTypes);
			if(hasChanged){
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			//Ask user to update recalls for patients if they changed the DefaultInterval.
			if(_intervalDefaultlOld!=RecallTypeCur.DefaultInterval) {
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Default interval has been changed.  "
					+"Please note that this change will not affect patients with intervals that were set manually.\r\n"
					+"Reset all other current patient intervals of this type?")) {
					try {
						Recalls.UpdateDefaultIntervalForPatients(RecallTypeCur.RecallTypeNum,_intervalDefaultlOld);//SP-RECALL: the OpenPMS API's applyRecallTypeInterval
					}
					catch(OpenPmsDentalBusiness.Api.ApiException ex) {
						MessageBox.Show(this,Lan.g(this,"The recall type was saved; the patients' intervals were not reset:")+" "+ex.Message);
					}
				}
				_intervalDefaultlOld=RecallTypeCur.DefaultInterval;//asked once, also when the blockouts below are refused
			}
			if(ListTools.TryCompareList(_listDefsCur, _listDefsOld)) {
				DialogResult=DialogResult.OK;
				return;
			}
			//Update DefLinks if any Restricted-To Blockouts changed
			List<long> listRestrictionBlockoutDefNums=_listDefsCur.Select(x => x.DefNum).ToList();
			bool isSaved=SetupSaveL.TrySave(() => DefLinks.SetLinks(DefLinkType.RecallType,RecallTypeCur.RecallTypeNum,listRestrictionBlockoutDefNums,
				_listDefsOld.ConvertAll(x => new DefLink { DefNum=x.DefNum,FKey=RecallTypeCur.RecallTypeNum,LinkType=DefLinkType.RecallType })));
			if(!isSaved) {
				return;//the recall type itself is saved; the window stays open to save its blockouts again
			}
			DialogResult=DialogResult.OK;
		}

	}
}