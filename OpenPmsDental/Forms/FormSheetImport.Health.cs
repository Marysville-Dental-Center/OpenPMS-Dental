// The import window's rows of allergies, medications and problems: each stands for one row of the patient's chart (docs/specs/api-chart-clinical.md, section 9, bugs 106 to 115). What a form
// cannot tell apart is listed without a tick, for staff to choose.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		#region Names that look alike
		///<summary>By kind (Allergy, Disease, MedicationPat): what the patient has now, and what the practice's list offers. Read once.</summary>
		private readonly Dictionary<Type,(List<string> listNamesPat,List<string> listNamesList)> _dictionaryNames=new Dictionary<Type,(List<string>,List<string>)>();
		///<summary>The grid is filled again with every click.</summary>
		private readonly Dictionary<(Type type,string name),string> _dictionaryHints=new Dictionary<(Type,string),string>();

		private (List<string> listNamesPat,List<string> listNamesList) GetNames(Type type) {
			if(_dictionaryNames.TryGetValue(type,out (List<string>,List<string>) names)) {
				return names;
			}
			if(type==typeof(Allergy)) {
				List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
				names=(NameLikeness.GetNames(Allergies.GetAll(_patient.PatNum,showInactive:false),listAllergyDefs),NameLikeness.GetListNames(listAllergyDefs));
			}
			else if(type==typeof(Disease)) {
				names=(NameLikeness.GetNames(Diseases.Refresh(_patient.PatNum,showActiveOnly:true)),NameLikeness.GetListNamesProblems());
			}
			else {
				names=(NameLikeness.GetNames(MedicationPats.Refresh(_patient.PatNum,includeDiscontinued:false)),NameLikeness.GetListNamesMeds());
			}
			_dictionaryNames.Add(type,names);
			return names;
		}

		///<summary>The name that this row adds to the patient's allergies, problems or medications; null when it adds none.</summary>
		private string GetNameAdded(ImportRow importRow) {
			if(!IsHealthRow(importRow) || importRow.OldValObj!=null) {
				return null;
			}
			if(EFormCur!=null) {
				return importRow.TypeObj==typeof(MedicationPat) ? importRow.MedName : importRow.NewValDisplay;
			}
			if(importRow.ImpValObj is long) {
				return importRow.FieldDisplay??importRow.FieldName;//typed by the patient; staff pick the medication
			}
			return importRow.ImpValDisplay=="Y" ? importRow.FieldName : null;
		}

		///<summary>What the grid says beside a name that looks almost like another one (docs/specs/api-chart-clinical.md, 4.18). It is only shown: it is no part of what the row imports.</summary>
		private string GetNameHint(ImportRow importRow) {
			string name=GetNameAdded(importRow);
			if(string.IsNullOrWhiteSpace(name)) {
				return "";
			}
			if(!_dictionaryHints.TryGetValue((importRow.TypeObj,name),out string hint)) {
				(List<string> listNamesPat,List<string> listNamesList)=GetNames(importRow.TypeObj);
				hint=NameLikeness.GetHint(name,listNamesPat,listNamesList,isMedication:importRow.TypeObj==typeof(MedicationPat));
				_dictionaryHints.Add((importRow.TypeObj,name),hint);
			}
			return hint;
		}

		///<summary>The row's line in the Audit Trail: what is imported, without the hint. A row of an eForm's allergies, medications or problems has no field name, and what it adds stands under New Value (bug 123).</summary>
		private string GetImportLogLine(ImportRow importRow) {
			string fieldName=importRow.FieldDisplay??importRow.FieldName;
			string valueNew=importRow.ImpValDisplay;
			if(IsEFormHealthRow(importRow)) {
				fieldName=importRow.TypeObj==typeof(Allergy) ? "Allergy" : importRow.TypeObj==typeof(Disease) ? "Problem" : "Medication";
				if(importRow.DoAdd) {
					valueNew=importRow.NewValDisplay+" "+valueNew;
				}
			}
			return PatientFormsList.GetImportLogLine(fieldName,importRow.OldValDisplay,valueNew);
		}
		#endregion Names that look alike

		#region Medical history sheet
		private static string GetSheetMedName(MedicationPat medicationPat) {
			return medicationPat.MedicationNum==0 ? medicationPat.MedDescript : Medications.GetDescription(medicationPat.MedicationNum);//as SheetFiller puts it on the sheet
		}

		private bool IsMedAnsweredNo(List<SheetField> listSheetFieldsCheckMed,SheetField sheetFieldMed) {
			SheetField sheetFieldChecked=GetRelatedMedicalCheckBoxes(listSheetFieldsCheckMed,sheetFieldMed).Find(x => x.FieldValue!="");
			return sheetFieldChecked!=null && sheetFieldChecked.RadioButtonValue!="Y";
		}

		private static string GetSameNameDisplay(string name,string text) {
			return string.IsNullOrWhiteSpace(text) ? name : name+" ("+text.Trim()+")";
		}

		///<summary>The sheet says No to a name the patient has more than once. importRow is the row of the first of listSame, which has each with its text; the others get a row of their own.
		///None is ticked when nobody can tell which one is meant.</summary>
		private void AddRowsOfSameName(ImportRow importRow,List<(object obj,string text)> listSame,bool isWhichUnknown) {
			for(int i=0;i<listSame.Count;i++) {
				ImportRow importRowSame=importRow;
				if(i>0) {
					importRowSame=new ImportRow { FieldName=importRow.FieldName,OldValDisplay=importRow.OldValDisplay,OldValObj=listSame[i].obj,NewValDisplay=importRow.NewValDisplay,
						NewValObj=importRow.NewValObj,ImpValDisplay=importRow.ImpValDisplay,ImpValObj=importRow.ImpValObj,TypeObj=importRow.TypeObj };
					_listImportRows.Add(importRowSame);
				}
				if(listSame.Count>1) {
					importRowSame.FieldDisplay=GetSameNameDisplay(importRow.FieldName,listSame[i].text);
				}
				importRowSame.DoImport=!isWhichUnknown;
				importRowSame.IsImportRed=isWhichUnknown;
			}
		}

		///<summary>What is stopped before what is added or set active, so that nothing is stopped that the same form adds.</summary>
		private static List<ImportRow> OrderStopsFirst(IEnumerable<ImportRow> listImportRows) {
			return listImportRows.OrderBy(x => x.DoRemove || x.ImpValDisplay=="N" ? 0 : 1).ToList();
		}
		#endregion Medical history sheet

		#region eForm
		///<summary>Marks the row of this very allergy, medication or problem of the patient to be stopped. Without a tick it is only offered.</summary>
		private void SetRemove(object objPat,string newValDisplay,bool isTicked=true) {
			ImportRow importRow=_listImportRows.Find(x => x.OldValObj==objPat);
			importRow.DoRemove=true;//this is our trigger to remove it
			importRow.NewValDisplay=newValDisplay;
			importRow.DoImport=isTicked;
			SetEFormHealthDisplay(importRow);
		}

		///<summary>The row that says that the form contradicts itself (HealthImportMatch.SaysBoth).</summary>
		private void AddRowOfBoth(string newValDisplay) {
			_listImportRows.Add(new ImportRow { FieldName="",OldValDisplay="",NewValDisplay=newValDisplay,IsNewValRed=true,
				ImpValDisplay=Lan.g(this,"(the form says both: ask the patient)"),IsImportRed=true,IsNote=true });
		}

		private bool IsEFormHealthRow(ImportRow importRow) {
			return EFormCur!=null && IsHealthRow(importRow);
		}

		///<summary>What the row says that it does, after its tick was set or taken away.</summary>
		private void SetEFormHealthDisplay(ImportRow importRow) {
			if(!IsEFormHealthRow(importRow)) {
				return;
			}
			if(importRow.DoRemove) {
				importRow.ImpValDisplay=importRow.DoImport ? "(mark inactive)" : "(tick to mark inactive)";
			}
			else if(importRow.DoAdd) {
				importRow.ImpValDisplay=importRow.DoImport ? "(add)" : "(tick to add)";
			}
		}

		///<summary>Staff's own answer to a row of an eForm: Yes, the patient has or takes it; No, not; Unknown leaves the chart as it is.</summary>
		private void AnswerEFormHealthRow(ImportRow importRow,YN answer) {
			if(answer==YN.Unknown) {
				importRow.DoImport=false;
			}
			else if(importRow.OldValObj==null) {
				importRow.DoAdd=true;
				importRow.DoImport=answer==YN.Yes;
			}
			else if(answer==YN.No) {
				importRow.DoRemove=true;
				importRow.MedDoImportCol2=false;
				importRow.DoImport=true;
			}
			else {
				if(importRow.DoRemove) {
					importRow.ImpValDisplay="";
				}
				importRow.DoRemove=false;
				importRow.DoImport=importRow.MedDoImportCol2;
			}
			SetEFormHealthDisplay(importRow);
		}
		#endregion eForm
	}
}
