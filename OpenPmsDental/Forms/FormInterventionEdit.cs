using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormInterventionEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Intervention InterventionCur;
		///<summary>This bool will determine if we show every intervention type we support or only a specific subset related to the form we launch from.  Currently only set to true when adding an intervention from FormInterventions when pressing the Add button.</summary>
		public bool IsAllTypes;
		///<summary>Do not let them edit historical interventions, the OK button will be disabled if this is false.</summary>
		public bool IsSelectionMode;
		private List<EhrCode> _listEhrCodes;
		private Dictionary<string,string> _dictionaryValueCodeSets;
		///<summary>The grid's title from the designer, kept so FillGrid can add the import message to it and take it off again.</summary>
		private string _titleGrid;

		public FormInterventionEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Intervention>(textNote,nameof(Intervention.Note));
			Lan.F(this);
		}

		///<summary></summary>
		private void FormInterventionEdit_Load(object sender,EventArgs e) {
			comboCodeSet.Enabled=IsSelectionMode;//only allow changing code set if IsSelectionMode
			gridMain.AllowSelection=IsSelectionMode;//only allow changing the selected intervention code if IsSelectionMode
			_dictionaryValueCodeSets=new Dictionary<string,string>();
			comboCodeSet.Items.Add("All");
			//The 2027 catalog's value sets (EHR-7, section 8): the BMI medications are CMS69's 2027 sets, and Dialysis is "Dialysis Services" (E-28).
			List<KeyValuePair<string,string>> listValueSets=CqmDataEntry.GetInterventionValueSets(InterventionCur.CodeSet,IsAllTypes);
			for(int i=0;i<listValueSets.Count;i++) {
				comboCodeSet.Items.Add(listValueSets[i].Key);
				_dictionaryValueCodeSets.Add(listValueSets[i].Key,listValueSets[i].Value);
			}
			comboCodeSet.SelectedIndex=0;
			//need to set the comboCodeSet based on InterventionCur sent in
			int idxCodeSet=0;//this will be the index to set the comboCodeSet to if found in a subset of codes, otherwise defaults to All (index 0).
			foreach(string val in _dictionaryValueCodeSets.Values) {
				idxCodeSet++;
				_listEhrCodes=EhrCodes.GetForValueSetOIDs(new List<string> { val },true);
				for(int i=0;i<_listEhrCodes.Count;i++) {
					if(_listEhrCodes[i].CodeValue==InterventionCur.CodeValue && _listEhrCodes[i].CodeSystem==InterventionCur.CodeSystem) {
						comboCodeSet.SelectedIndex=idxCodeSet;
						break;
					}
				}
			}
			textDate.Text=InterventionCur.DateEntry.ToShortDateString();
			textNote.Text=InterventionCur.Note;
			checkPatientDeclined.Checked=InterventionCur.IsPatDeclined;
			_titleGrid=gridMain.Title;
			FillGrid();
			//Said once on load as well, when no list of the window has a code (EHR-7): a new intervention cannot be entered until the import.
			if(IsSelectionMode && EhrCodes.GetForValueSetOIDs(new List<string>(_dictionaryValueCodeSets.Values),true).Count==0) {
				MsgBox.Show(this,"The codes of these intervention lists come from the EHR value sets of the 2027 release and the code-system tables; run the Code System Importer in Setup | Chart | EHR.");
			}
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn("Code",70);
			gridMain.Columns.Add(col);
			col=new GridColumn("CodeSystem",90);
			gridMain.Columns.Add(col);
			col=new GridColumn("Description",200);
			gridMain.Columns.Add(col);
			string selectedValue=comboCodeSet.SelectedItem.ToString();
			List<string> listValSetOIDs=new List<string>();
			if(selectedValue=="All") {
				listValSetOIDs=new List<string>(_dictionaryValueCodeSets.Values);
			}
			else {//this will limit the codes to only one value set oid
				listValSetOIDs.Add(_dictionaryValueCodeSets[selectedValue]);
			}
			_listEhrCodes=EhrCodes.GetForValueSetOIDs(listValSetOIDs,true);//these codes will exist in the corresponding table or will not be in the list
			//Empty until the office imports the 2027 release and the code-system tables (EHR-7): the grid's title says so, instead of an empty list
			//that only fails on save.
			if(_listEhrCodes.Count==0) {
				gridMain.Title=_titleGrid+" - "+Lan.g(this,"none: the codes of these intervention lists come from the EHR value sets of the 2027 release and the code-system tables; run the Code System Importer in Setup | Chart | EHR.");
			}
			else {
				gridMain.Title=_titleGrid;
			}
			//A saved intervention whose code is in none of these 2027 lists (a 2014 Dialysis Education or Related Services row, E-28, or a row saved
			//before the import) keeps its code as a row of its own, selected below, so saving again never drops it (as FormEhrNotPerformedEdit keeps
			//a saved reason).
			int idxSavedCode=-1;
			if(!InterventionCur.IsNew && !string.IsNullOrEmpty(InterventionCur.CodeValue)
				&& !_listEhrCodes.Exists(x => x.CodeValue==InterventionCur.CodeValue && x.CodeSystem==InterventionCur.CodeSystem))
			{
				EhrCode ehrCodeSaved=new EhrCode();
				ehrCodeSaved.CodeValue=InterventionCur.CodeValue;
				ehrCodeSaved.CodeSystem=InterventionCur.CodeSystem;
				_listEhrCodes.Add(ehrCodeSaved);
				idxSavedCode=_listEhrCodes.Count-1;
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			int idxSelected=-1;
			for(int i=0;i<_listEhrCodes.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listEhrCodes[i].CodeValue);
				row.Cells.Add(_listEhrCodes[i].CodeSystem);
				//Retrieve description from the associated table
				string descript=GetDescription(_listEhrCodes[i]);
				if(i==idxSavedCode) {
					descript=Lan.g(this,"(saved code, not in this list)")+" "+descript;
				}
				row.Cells.Add(descript);
				gridMain.ListGridRows.Add(row);
				if(_listEhrCodes[i].CodeValue==InterventionCur.CodeValue && _listEhrCodes[i].CodeSystem==InterventionCur.CodeSystem) {
					idxSelected=i;
				}
			}
			gridMain.EndUpdate();
			if(idxSelected>-1) {
				gridMain.SetSelected(idxSelected,true);
				gridMain.ScrollToIndex(idxSelected);
			}
		}

		///<summary>The code's description from the table of its code system, or "" when the table does not hold it.</summary>
		private string GetDescription(EhrCode ehrCode) {
			switch(ehrCode.CodeSystem) {
				case "CPT":
					Cpt cpt=Cpts.GetByCode(ehrCode.CodeValue);
					if(cpt!=null) {
						return cpt.Description;
					}
					break;
				case "HCPCS":
					Hcpcs hcpcs=Hcpcses.GetByCode(ehrCode.CodeValue);
					if(hcpcs!=null) {
						return hcpcs.DescriptionShort;
					}
					break;
				case "ICD9CM":
					ICD9 iCD9=ICD9s.GetByCode(ehrCode.CodeValue);
					if(iCD9!=null) {
						return iCD9.Description;
					}
					break;
				case "ICD10CM":
					Icd10 icd10=Icd10s.GetByCode(ehrCode.CodeValue);
					if(icd10!=null) {
						return icd10.Description;
					}
					break;
				case "RXNORM":
					return RxNorms.GetDescByRxCui(ehrCode.CodeValue);
				case "SNOMEDCT":
					Snomed snomed=Snomeds.GetByCode(ehrCode.CodeValue);
					if(snomed!=null) {
						return snomed.Description;
					}
					break;
			}
			return "";
		}

		private void comboCodeSet_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(InterventionCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")) {
				return;
			}
			if(ClinicalL.TrySave(() => Interventions.Delete(InterventionCur.InterventionNum))) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//validate--------------------------------------
			DateTime date;
			if(textDate.Text=="") {
				MsgBox.Show(this,"Please enter a date.");
				return;
			}
			try {
				date=DateTime.Parse(textDate.Text);
			}
			catch {
				MsgBox.Show(this,"Please fix date first.");
				return;
			}
			string codeVal="";
			string codeSys="";
			if(gridMain.GetSelectedIndex()==-1) {//no intervention code selected
				MsgBox.Show(this,"You must select a code for this intervention.");
				return;
			}
			codeVal=_listEhrCodes[gridMain.GetSelectedIndex()].CodeValue;
			codeSys=_listEhrCodes[gridMain.GetSelectedIndex()].CodeSystem;
			//save--------------------------------------
			//Intervention grid may contain medications, have to insert a new med if necessary and load FormMedPat for user to input data
			if(codeSys=="RXNORM" && !checkPatientDeclined.Checked) {
				//codeVal will be RxCui of medication, see if it already exists in Medication table
				Medication medication=Medications.GetMedicationFromDbByRxCui(PIn.Long(codeVal));
				if(medication==null && ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: found or made by the API, which signals the other computers
					if(!ClinicalL.TrySave(() => medication=HealthSaves.FindOrCreateMedication(PIn.Long(codeVal)))) {
						return;
					}
					Medications.RefreshCache();//refresh cache to include new medication
				}
				if(medication==null) {//no med with this RxCui, create one
					medication=new Medication();
					Medications.Insert(medication);//so that we will have the primary key
					medication.GenericNum=medication.MedicationNum;
					medication.RxCui=PIn.Long(codeVal);
					medication.MedName=RxNorms.GetDescByRxCui(codeVal);
					Medications.Update(medication);
					Medications.RefreshCache();//refresh cache to include new medication
				}
				MedicationPat medicationPat=new MedicationPat();
				medicationPat.PatNum=InterventionCur.PatNum;
				medicationPat.ProvNum=InterventionCur.ProvNum;
				medicationPat.MedicationNum=medication.MedicationNum;
				medicationPat.RxCui=medication.RxCui;
				medicationPat.DateStart=date;
				using FormMedPat formMedPat=new FormMedPat();
				formMedPat.MedicationPatCur=medicationPat;
				formMedPat.IsNew=true;
				formMedPat.ShowDialog();
				if(formMedPat.DialogResult!=DialogResult.OK) {
					return;
				}
				if(formMedPat.MedicationPatCur.DateStart.Date<InterventionCur.DateEntry.AddMonths(-6).Date || formMedPat.MedicationPatCur.DateStart.Date>InterventionCur.DateEntry.Date) {
					MsgBox.Show(this,"The medication order just entered is not within the 6 months prior to the date of this intervention.  You can modify the date of the medication order in the patient's medical history section.");
				}
				DialogResult=DialogResult.OK;
				return;
			}
			Intervention interventionOld=InterventionCur.Copy();
			InterventionCur.DateEntry=date;
			InterventionCur.CodeValue=codeVal;
			InterventionCur.CodeSystem=codeSys;
			InterventionCur.Note=textNote.Text;
			InterventionCur.IsPatDeclined=checkPatientDeclined.Checked;
			string selectedCodeSet=comboCodeSet.SelectedItem.ToString().Split(new char[]{' '},StringSplitOptions.RemoveEmptyEntries)[0];
			if(IsAllTypes) {//CodeSet will be set by calling function unless showing all types, in which case we need to determine which InterventionCodeSet to assign
				if(selectedCodeSet=="All") {//All types showing and set to All, have to determine which InterventionCodeSet this code belongs to
					List<string> listVSFound=new List<string>();
					foreach(KeyValuePair<string,string> kvp in _dictionaryValueCodeSets) {
						List<EhrCode> listEhrCodes=EhrCodes.GetForValueSetOIDs(new List<string> { kvp.Value },true);
						for(int i=0;i<listEhrCodes.Count;i++) {
							if(listEhrCodes[i].CodeValue==codeVal) {
								listVSFound.Add(kvp.Key);
								break;
							}
						}
					}
					if(listVSFound.Count>1) {//Selected code found in more than one value set, ask the user which InterventionCodeSet to assign to this intervention
						InputBox inputBox=new InputBox(Lan.g(this,"The selected code belongs to more than one intervention code set.  Select the code set to assign to this intervention from the list below."),listVSFound);
						inputBox.ShowDialog();
						if(inputBox.IsDialogCancel) {
							return;
						}
						if(inputBox.SelectedIndex==-1) {
							MsgBox.Show(this,"You must select an intervention code set for the selected code.");
							return;
						}
						selectedCodeSet=listVSFound[inputBox.SelectedIndex].Split(new char[] { ' ' },StringSplitOptions.RemoveEmptyEntries)[0];
					}
					else if(listVSFound.Count==1) {//a code from exactly one set, use that for the InterventionCodeSet
						selectedCodeSet=listVSFound[0].Split(new char[] { ' ' },StringSplitOptions.RemoveEmptyEntries)[0];
					}
					else {//a saved code that is in none of the 2027 lists (FillGrid keeps it as a row): it keeps its code set
						selectedCodeSet=InterventionCur.CodeSet.ToString();
					}
				}
				InterventionCur.CodeSet=(InterventionCodeSet)Enum.Parse(typeof(InterventionCodeSet),selectedCodeSet);
			}
			//Nutrition is used for both nutrition and physical activity counseling for children, we have to determine which set this code belongs to
			else if(InterventionCur.CodeSet==InterventionCodeSet.Nutrition && selectedCodeSet!="Nutrition") {//Nutrition set by calling form, user is showing all or physical activity codes only
				if(selectedCodeSet=="All") {//showing all codes from Nutrition and PhysicalActivity interventions, determine which set it belongs to
					//No codes exist in both code sets, so if it is not in the PhysicalActivity code set, we can safely assume this is a Nutrition intervention
					List<EhrCode> listEhrCodes=EhrCodes.GetForValueSetOIDs(new List<string> { _dictionaryValueCodeSets[InterventionCodeSet.PhysicalActivity.ToString()+" Counseling"] },true);
					for(int i=0;i<listEhrCodes.Count;i++) {
						if(listEhrCodes[i].CodeValue==codeVal) {
							InterventionCur.CodeSet=InterventionCodeSet.PhysicalActivity;
							break;
						}
					}
				}
				else {
					InterventionCur.CodeSet=InterventionCodeSet.PhysicalActivity;
				}
			}
			//if not all types, and not Nutrition with All or PhysicalActivity selected in combo box, the code set sent in by calling form will remain the code set for this intervention
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(ClinicalL.TrySave(() => HealthSaves.SaveRow(InterventionCur,interventionOld,InterventionCur.IsNew),InterventionCur,interventionOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(InterventionCur.IsNew) {
				Interventions.Insert(InterventionCur);
				DialogResult=DialogResult.OK;
				return;
			}
			Interventions.Update(InterventionCur);
			DialogResult=DialogResult.OK;
		}

	}
}