// The rows and the clicks that the actions of the health history, the chart and the EHR windows share.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	///<summary>What the clinical actions stand on. A preference another action could have left is set here each time.</summary>
	internal static class ClinicalRows {
		///<summary>SNOMED CT's code of a pregnancy, the program's own default.</summary>
		public const string PREGNANT="77386006";

		///<summary>A patient with a provider, and the settings of a new practice.</summary>
		public static void Start(TrialContext trialContext) {
			Prefs.UpdateBool(PrefName.ShowFeatureEhr,false);
			Prefs.UpdateLong(PrefName.AllergiesIndicateNone,0);
			Prefs.UpdateLong(PrefName.MedicationsIndicateNone,0);
			Prefs.UpdateLong(PrefName.ProblemsIndicateNone,0);
			Prefs.UpdateString(PrefName.PregnancyDefaultCodeValue,PREGNANT);
			Prefs.UpdateString(PrefName.PregnancyDefaultCodeSystem,"SNOMEDCT");
			Prefs.RefreshCache();
			//A definition that the action before had made on the way: one side may not have it, or in another place, and that must not be seen in the actions after it.
			DataCore.NonQ("DELETE FROM disease WHERE DiseaseDefNum IN (SELECT DiseaseDefNum FROM diseasedef WHERE DiseaseName IN ('Pregnant','UNKNOWN PROBLEM','Trial anemia'))");
			if(DataCore.NonQ("DELETE FROM diseasedef WHERE DiseaseName IN ('Pregnant','UNKNOWN PROBLEM','Trial anemia')")>0) {
				DiseaseDefs.RefreshCache();
			}
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["provider"]=patient.PriProv;
			PatientNotes.Refresh(patient.PatNum,patient.Guarantor);//the row every window of the chart finds or makes
		}

		public static void StartEhr(TrialContext trialContext) {
			Start(trialContext);
			Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);
			Prefs.RefreshCache();
		}

		public static Patient GetPatient(TrialContext trialContext) {
			return Patients.GetPat(trialContext.Keys["patient"]);
		}

		///<summary>Two allergies on the patient's list, a third definition nobody has, and the one that is called Other.</summary>
		public static void ArrangeAllergies(TrialContext trialContext) {
			Start(trialContext);
			AddAllergyDefs(trialContext);
			trialContext.Keys["allergy"]=AllergyT.CreateAllergy(trialContext.Keys["patient"],trialContext.Keys["penicillin"],"Rash").AllergyNum;
			trialContext.Keys["second allergy"]=AllergyT.CreateAllergy(trialContext.Keys["patient"],trialContext.Keys["latex"],"Itching").AllergyNum;
		}

		public static void AddAllergyDefs(TrialContext trialContext) {
			trialContext.Keys["penicillin"]=AllergyDefT.CreateAllergyDef("Trial penicillin").AllergyDefNum;
			trialContext.Keys["latex"]=AllergyDefT.CreateAllergyDef("Trial latex").AllergyDefNum;
			trialContext.Keys["pollen"]=AllergyDefT.CreateAllergyDef("Trial pollen").AllergyDefNum;
			trialContext.Keys["other"]=AllergyDefT.CreateAllergyDef("Other").AllergyDefNum;
		}

		///<summary>Two problems of the patient, a third definition nobody has, and the one that is called Other.</summary>
		public static void ArrangeProblems(TrialContext trialContext) {
			Start(trialContext);
			AddDiseaseDefs(trialContext);
			trialContext.Keys["problem"]=DiseaseT.CreateDisease(trialContext.Keys["patient"],trialContext.Keys["asthma"],DateTime.Today.AddYears(-2),patNote:"Uses a spray").DiseaseNum;
			trialContext.Keys["second problem"]=DiseaseT.CreateDisease(trialContext.Keys["patient"],trialContext.Keys["diabetes"],DateTime.Today.AddYears(-1)).DiseaseNum;
		}

		///<summary>At the end of the practice's list, whose places have no gap.</summary>
		public static void AddDiseaseDefs(TrialContext trialContext) {
			DiseaseDefs.RefreshCache();
			DiseaseDefs.FixItemOrders();
			trialContext.Keys["asthma"]=AddDiseaseDef("Trial asthma","195967001");
			trialContext.Keys["diabetes"]=AddDiseaseDef("Trial diabetes","73211009");
			trialContext.Keys["gout"]=AddDiseaseDef("Trial gout","90560007");
			trialContext.Keys["other"]=AddDiseaseDef("Other","");
		}

		public static long AddDiseaseDef(string name,string snomedCode) {
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode=snomedCode,
				ItemOrder=PIn.Int(DataCore.GetScalar("SELECT COALESCE(MAX(ItemOrder),-1)+1 FROM diseasedef")) };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			return diseaseDef.DiseaseDefNum;
		}

		///<summary>Two medications of the patient, one of a brand, and a third in the list.</summary>
		public static void ArrangeMedications(TrialContext trialContext) {
			Start(trialContext);
			AddMedications(trialContext);
			trialContext.Keys["medicationpat"]=AddMedicationPat(trialContext,"lisinopril","One each morning");
			trialContext.Keys["second medicationpat"]=AddMedicationPat(trialContext,"brand","Two in the evening");
		}

		public static void AddMedications(TrialContext trialContext) {
			DataCore.NonQ("UPDATE medication SET RxCui=0 WHERE RxCui IN (29046,6809,1191)");//of the actions before: the window refuses a code that another medication has
			trialContext.Keys["lisinopril"]=MedicationT.CreateMedication("Trial lisinopril","29046",isGeneric:true).MedicationNum;
			trialContext.Keys["metformin"]=MedicationT.CreateMedication("Trial metformin","6809",isGeneric:true).MedicationNum;
			AddRxNorm("1191","Trial aspirin");
			trialContext.Keys["third"]=MedicationT.CreateMedication("Trial aspirin","",isGeneric:true).MedicationNum;
			Medication medication=new Medication { MedName="Trial brand of metformin",GenericNum=trialContext.Keys["metformin"],Notes="" };
			trialContext.Keys["brand"]=Medications.Insert(medication);
			Medications.RefreshCache();
		}

		public static long AddMedicationPat(TrialContext trialContext,string medication,string patNote) {
			return MedicationPats.Insert(new MedicationPat { PatNum=trialContext.Keys["patient"],MedicationNum=trialContext.Keys[medication],PatNote=patNote,DateStart=DateTime.Today.AddYears(-1),
				ProvNum=trialContext.Keys["provider"],RxCui=Medications.GetMedication(trialContext.Keys[medication]).RxCui,MedDescript="",ErxGuid="" });
		}

		public static void AddReminderRule(EhrCriterion ehrCriterion,long criterionFK) {
			ReminderRules.Insert(new ReminderRule { ReminderCriterion=ehrCriterion,CriterionFK=criterionFK,CriterionValue="",Message="Ask about it at each visit" });
		}

		///<summary>A code of the value sets of the measures, as their import leaves it, in the table of its code system too.</summary>
		public static void AddEhrCode(string valueSetOid,string codeValue,string codeSystem,string description) {
			if(DataCore.GetScalar("SELECT COUNT(*) FROM ehrcode WHERE ValueSetOID='"+POut.String(valueSetOid)+"' AND CodeValue='"+POut.String(codeValue)+"'")=="0") {
				OpenPmsDentalBusiness.Crud.EhrCodeCrud.Insert(new EhrCode { MeasureIds="",ValueSetName="Trial",ValueSetOID=valueSetOid,QDMCategory="",CodeValue=codeValue,Description=description,CodeSystem=codeSystem,
					CodeSystemOID="" });
			}
			if(codeSystem=="SNOMEDCT") {
				AddSnomed(codeValue,description);
			}
			else if(codeSystem=="RXNORM") {
				AddRxNorm(codeValue,description);
			}
			else if(codeSystem=="LOINC") {
				AddLoinc(codeValue,description);
			}
			FillCodeSystem(codeSystem);
			EhrCodes.UpdateList();
		}

		///<summary>The program takes a code system as imported when its table has more rows than a minimum. Made-up codes fill it up to there.</summary>
		private static void FillCodeSystem(string codeSystem) {
			long countInDb=EhrCodes.GetCodeCountInDb(codeSystem);
			int countMissing=(int)(EhrCodes.GetCodeCountMinimum(codeSystem)+1-countInDb);
			if(countMissing<=0) {
				return;
			}
			IEnumerable<string> listCodes=Enumerable.Range(1,countMissing).Select(x => (990000000+countInDb+x).ToString(CultureInfo.InvariantCulture));
			if(codeSystem=="SNOMEDCT") {
				DataCore.NonQ("INSERT INTO snomed (SnomedCode,Description) VALUES "+string.Join(",",listCodes.Select(x => "('"+x+"','Trial code "+x+"')")));
				return;
			}
			foreach(string code in listCodes) {
				if(codeSystem=="RXNORM") {
					AddRxNorm(code,"Trial code "+code);
				}
				else if(codeSystem=="LOINC") {
					AddLoinc(code,"Trial code "+code);
				}
				else {
					throw new ArgumentException("No table is filled for "+codeSystem+".",nameof(codeSystem));
				}
			}
		}

		public static void AddRxNorm(string code,string description) {
			if(RxNorms.GetByRxCUI(code)==null) {
				RxNorms.Insert(new RxNorm { RxCui=code,MmslCode="",Description=description });
			}
		}

		public static void AddSnomed(string code,string description) {
			if(Snomeds.GetByCode(code)==null) {
				Snomeds.Insert(new Snomed { SnomedCode=code,Description=description });
			}
		}

		public static void AddLoinc(string code,string name) {
			if(Loincs.GetByCode(code)==null) {
				Loincs.Insert(new Loinc { LoincCode=code,NameLongCommon=name,NameShort=name,Component=name,UnitsUCUM="",UnitsRequired=false });
			}
		}
	}

	internal static class ClinicalWindows {
		///<summary>Opens the window as its caller does, does the clicks in it, and says how it closed.</summary>
		public static void Show<T>(TrialContext trialContext,T form,Action<T> action) where T:Form {
			using(form) {
				Answer(trialContext,typeof(T).Name,x => action((T)x));
				trialContext.Say(typeof(T).Name+" closed with",form.ShowDialog());
			}
		}

		///<summary>The same for a WPF window; the clicks go to the frame it is in.</summary>
		public static void ShowFrm(TrialContext trialContext,FrmODBase frm,Action<Form> action) {
			Answer(trialContext,frm.GetType().Name,action);
			frm.ShowDialog();
			trialContext.Say(frm.GetType().Name+" closed with",frm.IsDialogOK);
		}

		///<summary>What is clicked in a window that another opens. Set again before the same window opens for something else.</summary>
		public static void Answer(TrialContext trialContext,string window,Action<Form> action) {
			trialContext.Windows[window]=action;
		}

		///<summary>A click on a check box, with what its window does then.</summary>
		public static void Check(object window,string checkBox,bool isChecked) {
			OpenPmsDental.UI.CheckBox checkBoxFound=Get<OpenPmsDental.UI.CheckBox>(window,checkBox);
			if(!checkBoxFound.Enabled) {
				throw new ControlIsOffException(checkBox+" is off in "+GetWindow(window).GetType().Name);
			}
			if(checkBoxFound.Checked==isChecked) {
				return;
			}
			checkBoxFound.Checked=isChecked;
			if(GetWindow(window).GetType().GetMethod(checkBox+"_Click",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!=null) {
				Press(window,checkBox+"_Click");
			}
		}

		///<summary>Adds to what a text box says. An old row can come twice, once for each way in which it is old, and each time something has to change.</summary>
		public static void TypeMore(object window,string textBox,string text) {
			object box=Get<object>(window,textBox);
			Type(window,textBox,(string)box.GetType().GetProperty("Text",typeof(string))!.GetValue(box)!+" and "+text);
		}

		///<summary>Types into the one text box of an InputBox.</summary>
		public static void InputText(Form form,string text) {
			Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextBox>().Single().Text=text;
		}

		public static ODGridClickEventArgs At(int col,int row) {
			return new ODGridClickEventArgs(col,row,MouseButtons.Left);
		}

		///<summary>Chooses the rows of a grid by what they stand for. A row that is not shown is said, and nothing is chosen for it.</summary>
		public static void Select<T>(TrialContext trialContext,object window,string grid,params Func<T,bool>[] arrayWhich) {
			GridOD gridOD=Get<GridOD>(window,grid);
			gridOD.SetAll(false);
			foreach(Func<T,bool> which in arrayWhich) {
				int index=gridOD.ListGridRows.FindIndex(x => x.Tag is T tag && which(tag));
				if(index<0) {
					trialContext.Say("Not in the list",grid);
					continue;
				}
				gridOD.SetSelected(index,true);
			}
		}

		///<summary>Chooses one problem in the problem list that another window opened.</summary>
		public static void PickProblem(TrialContext trialContext,string problem) {
			Answer(trialContext,nameof(FormDiseaseDefs),form => {
				Select<DiseaseDef>(trialContext,form,"gridMain",x => x.DiseaseDefNum==trialContext.Keys[problem]);
				Press(form,"butOK_Click");
			});
		}

		///<summary>Chooses one medication in the medication list that another window opened.</summary>
		public static void PickMedication(TrialContext trialContext,string medication) {
			Answer(trialContext,nameof(FormMedications),form => {
				Select<Medication>(trialContext,form,"gridAllMedications",x => x.MedicationNum==trialContext.Keys[medication]);
				Press(form,"butOK_Click");
			});
		}

		///<summary>The Medical window as the chart opens it.</summary>
		public static void InMedical(TrialContext trialContext,Action<FormMedical> action) {
			Patient patient=ClinicalRows.GetPatient(trialContext);
			Show(trialContext,new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient),action);
		}

		///<summary>What the clicks showed on the way, in the order of the list.</summary>
		public static string Join(IEnumerable<string> listTexts) {
			return string.Join("; ",listTexts);
		}
	}
}
