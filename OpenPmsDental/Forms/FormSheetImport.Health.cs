// The import window's rows of allergies, medications and problems: each stands for one row of the patient's chart (docs/specs/api-chart-clinical.md, section 9, bugs 106 to 115). What a form
// cannot tell apart is listed without a tick, for staff to choose.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		#region Names that look alike
		///<summary>By kind (Allergy, Disease, MedicationPat). Read once.</summary>
		private readonly Dictionary<Type,HealthNames> _dictionaryNames=new Dictionary<Type,HealthNames>();

		private HealthNames GetNames(Type type) {
			if(!_dictionaryNames.TryGetValue(type,out HealthNames healthNames)) {
				healthNames=type==typeof(Allergy) ? HealthNames.ForAllergies(_formImportRecords.GetAllergies(showInactive:true),_formImportRecords.GetAllergyDefs())
					: type==typeof(Disease) ? HealthNames.ForProblems(_formImportRecords.GetDiseases(showActiveOnly:false))
					: HealthNames.ForMedications(_formImportRecords.GetMedicationPats(includeDiscontinued:true));
				_dictionaryNames.Add(type,healthNames);
			}
			return healthNames;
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
				return "";//nothing is read for it
			}
			return GetNames(importRow.TypeObj).GetHint(name);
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
		///<summary>False when staff want to look again. One None takes away all that the chart has, and a patient who means "nothing new" checks it too: so Import names the entries, and the question begins at No.</summary>
		private bool IsNoneWanted() {
			List<string> listTexts=new List<string>();
			void AddText(Type type,string text) {
				List<ImportRow> listRows=_listImportRows.FindAll(x => x.IsByNone && x.DoRemove && x.DoImport && x.TypeObj==type);
				if(listRows.Count>0) {
					listTexts.Add(text+" "+Lan.g(this,"Make these inactive:")+" "+string.Join(", ",listRows.Select(x => x.OldValDisplay))+"?");
				}
			}
			AddText(typeof(Allergy),Lan.g(this,"The form says that the patient has no allergies."));
			AddText(typeof(Disease),Lan.g(this,"The form says that the patient has no problems."));
			return listTexts.Count==0
				|| MessageBox.Show(this,string.Join("\r\n\r\n",listTexts),"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>What the chart keeps active though the form says None and names none: a line for the allergies and one for the problems. Blank when nothing contradicts. A form that names one too contradicts itself, which its
		///row says (AddRowOfBoth).</summary>
		private string GetKeptAgainstNone(bool isForLog) {
			if(EFormCur==null) {
				return "";
			}
			List<string> listTexts=new List<string>();
			void AddText(Type type,string linkNone,string text) {
				if(IsCheckedEForm(linkNone)!=true || HealthImportMatch.SaysBoth(EFormCur.ListEFormFields,linkNone,isHiddenToo:true)) {
					return;
				}
				List<ImportRow> listRows=_listImportRows.FindAll(x => x.TypeObj==type && x.OldValObj!=null && !(x.DoRemove && x.DoImport));
				if(listRows.Count>0) {
					listTexts.Add(text+" "+string.Join(", ",listRows.Select(x => x.OldValDisplay))+".");
				}
			}
			//The Audit Trail's sentence is not translated, as its others.
			AddText(typeof(Allergy),"allergiesNone",isForLog ? "The form says no allergies; the chart keeps:" : Lan.g(this,"The form says that the patient has no allergies, but the chart keeps:"));
			AddText(typeof(Disease),"problemsNone",isForLog ? "The form says no problems; the chart keeps:" : Lan.g(this,"The form says that the patient has no problems, but the chart keeps:"));
			return string.Join("\r\n",listTexts);
		}

		///<summary>False when staff want to look again.</summary>
		private bool IsKeepingAgainstNoneWanted() {
			string textKept=GetKeptAgainstNone(isForLog:false);
			return textKept=="" || IsFormWrong(textKept);
		}

		private bool IsFormWrong(string text) {
			return MessageBox.Show(this,text+"\r\n\r\n"+Lan.g(this,"Is the form wrong?"),"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>After the form was marked as imported: what staff decided, with the names, as the import's other lines have them.</summary>
		private void LogKeptAgainstNone() {
			string textKept=GetKeptAgainstNone(isForLog:true);
			if(textKept!="") {
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(EnumPermType.SheetEdit,_patient.PatNum,textKept,0,LogSources.None,DateTime.Now));
			}
		}

		///<summary>A choice that the practice gave no stored value is no mistake of the form: its row shows the word (SetRowsWithoutStored).</summary>
		private void ShowNotValid(string fieldName,string fieldVal,string text) {
			if(EFormCur==null || !EFormCur.ListEFormFields.Exists(x => x.DbLink==fieldName && EFormFields.IsChoiceWithoutStored(x))) {
				MessageBox.Show(fieldVal+Lan.g(this,text));
			}
		}

		///<summary>What the patient chose stands in the row, though the chart has no such value: it is not imported.</summary>
		private void SetRowsWithoutStored() {
			if(EFormCur==null) {
				return;
			}
			foreach(EFormField eFormField in EFormCur.ListEFormFields.FindAll(x => EFormFields.IsChoiceWithoutStored(x))) {
				ImportRow importRow=_listImportRows.Find(x => x.FieldName==eFormField.DbLink && x.NewValObj==null && !x.IsSectionHeader);
				if(importRow!=null) {
					importRow.NewValDisplay=eFormField.ValueString;
					importRow.IsNewValRed=true;
				}
			}
		}

		///<summary>Marks the row of this very allergy, medication or problem of the patient to be stopped. Without a tick it is only offered.</summary>
		private void SetRemove(object objPat,string newValDisplay,bool isTicked=true,bool isByNone=false) {
			ImportRow importRow=_listImportRows.Find(x => x.OldValObj==objPat);
			importRow.DoRemove=true;//this is our trigger to remove it
			importRow.IsByNone=isByNone;
			importRow.NewValDisplay=newValDisplay;
			importRow.DoImport=isTicked;
			SetEFormHealthDisplay(importRow);
		}

		///<summary>The form's answer to this allergy or problem is neither a clear Yes nor a clear No, or it says both: a row without a tick, in the patient's words, for staff to decide. Import asks about it as long as nobody has.
		///listSame: the patient's active entries of that name.</summary>
		private void AddRowsUnclear(string words,string name,Type type,List<object> listSame) {
			if(listSame.Count==0 && (type==typeof(Allergy) ? _formImportRecords.GetAllergyDefForName(name)==null : DiseaseDefs.GetForName(name)==null)) {
				object objOther=FindOther(type,name);//the list lacks the name, and the chart has it as Other
				listSame=_listImportRows.FindAll(x => objOther!=null && IsSameEntry(x.OldValObj,objOther)).ConvertAll(x => x.OldValObj);
			}
			foreach(object objPat in listSame) {
				_listImportRows.Find(x => x.OldValObj==objPat).WordsUnclear=words;
				SetRemove(objPat,GetFormSays(words),isTicked:false);
			}
			if(listSame.Count>0) {
				return;
			}
			ImportRow importRow=new ImportRow { FieldName="",OldValDisplay="",NewValDisplay=name,TypeObj=type,DoAdd=true,WordsUnclear=words };
			SetEFormHealthDisplay(importRow);
			_listImportRows.Add(importRow);
		}

		///<summary>None with an answer that is no check mark: it stops nothing by itself, and staff are told.</summary>
		private void AddRowOfUnclearNone(string linkNone,Type type) {
			EFormField eFormField=EFormCur.ListEFormFields.Find(x => x.DbLink==linkNone && EFormYesNo.IsUnclear(x));
			if(eFormField==null) {
				return;
			}
			string words=EFormYesNo.GetWords(eFormField);
			_listImportRows.Add(new ImportRow { FieldName="",OldValDisplay="",NewValDisplay="None",IsNewValRed=true,ImpValDisplay=GetFormSays(words),IsImportRed=true,IsNote=true,TypeObj=type,WordsUnclear=words });
		}

		private string GetFormSays(string words) {
			return "("+Lan.g(this,"the form says:")+" "+words+")";
		}

		private bool HasUndecided() {
			return _listImportRows.Exists(x => x.IsUndecided);
		}

		private string GetUndecidedText() {
			return Lan.g(this,"The form's answer to these is neither a clear Yes nor a clear No, and nobody has decided yet:")+"\r\n"
				+string.Join("\r\n",_listImportRows.FindAll(x => x.IsUndecided).Select(x => GetUnclearLine(x)).Distinct())
				+(_listImportRows.Exists(x => x.IsUndecided && !x.IsNote) ? "\r\n\r\n"+Lan.g(this,"To answer No, or Yes, double-click the row in the column Import Value, and choose it in the small window.") : "");
		}

		private string GetUnclearLine(ImportRow importRow) {
			return (importRow.TypeObj==typeof(Allergy) ? Lan.g(this,"Allergy") : Lan.g(this,"Problem"))+": "+(importRow.OldValObj==null ? importRow.NewValDisplay : importRow.OldValDisplay)
				+" "+GetFormSays(importRow.WordsUnclear);
		}

		///<summary>Nothing of the form goes into the chart, because staff unticked it, answered No, or the chart has it all: the form is done all the same, and would wait for ever if it could not be marked. What is unclear has
		///to be answered first; a None that is no check mark has nothing to answer, so it doesn't stand in the way. Call when no row is ticked.</summary>
		private bool IsOnlyMarkingLeft() {
			return !_listImportRows.Exists(x => x.IsUndecided && !x.IsNote);
		}

		private bool IsMarkingWanted() {
			List<string> listLines=_listImportRows.FindAll(x => x.WordsUnclear!=null)
				.Select(x => GetUnclearLine(x)+(x.IsNote ? "" : ": "+(x.OldValObj==null ? Lan.g(this,"No") : Lan.g(this,"Yes")))).ToList();
			//What the patient named and nobody ticked. Names that the list lacks and the practice doesn't want as Other were asked about before (IsLeavingOutWanted).
			listLines.AddRange(_listImportRows.FindAll(x => x.WordsUnclear==null && x.ObjOther==null && !x.IsNote && !string.IsNullOrWhiteSpace(GetNameAdded(x)) && !(IsUnlisted(x) && IsOtherUnwanted(x)))
				.Select(x => Lan.g(this,"Not entered:")+" "+GetNameAdded(x)));
			string textKept=GetKeptAgainstNone(isForLog:false);
			if(textKept!="") {//the form and the chart contradict each other: one of them is wrong, and staff say which (owner, 2027-01-01)
				return IsFormWrong(Lan.g(this,"Nothing will be entered in the chart.")+(listLines.Count==0 ? "" : "\r\n\r\n"+string.Join("\r\n",listLines.Distinct()))+"\r\n\r\n"+textKept);
			}
			string question=Lan.g(this,"Nothing will be entered in the chart. Mark this form as imported?")+(listLines.Count==0 ? "" : "\r\n\r\n"+string.Join("\r\n",listLines.Distinct()));
			return MessageBox.Show(this,question,"",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>False when staff want to decide first. Once the form is imported nothing tells of these answers any more, so the question begins at No.</summary>
		private bool IsUndecidedWanted() {
			if(!HasUndecided()) {
				return true;
			}
			string question=GetUndecidedText()+"\r\n\r\n"+Lan.g(this,"If you go on, the chart stays as it is for them, and the form counts as imported. Go on without deciding?");
			return MessageBox.Show(this,question,"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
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
			if(importRow.WordsUnclear!=null) {
				importRow.IsImportRed=importRow.IsUndecided;
				if(importRow.IsDecided && !importRow.DoImport) {//else nothing would show what staff answered
					importRow.ImpValDisplay=importRow.OldValObj==null ? "(no)" : "(yes, stays active)";
					return;
				}
			}
			if(importRow.DoRemove) {
				importRow.ImpValDisplay=importRow.DoImport ? "(mark inactive)" : "(tick to mark inactive)";
			}
			else if(importRow.DoAdd) {
				importRow.ImpValDisplay=importRow.DoImport ? "(add)" : importRow.IsUndecided ? GetFormSays(importRow.WordsUnclear) : "(tick to add)";
			}
		}

		///<summary>Staff's own answer to a row of an eForm: Yes, the patient has or takes it; No, not; Unknown leaves the chart as it is.</summary>
		private void AnswerEFormHealthRow(ImportRow importRow,YN answer) {
			importRow.IsDecided=answer!=YN.Unknown;
			importRow.IsByNone=false;
			if(answer==YN.Unknown) {
				importRow.DoImport=false;
				importRow.DoRemove=importRow.DoRemove || (importRow.WordsUnclear!=null && importRow.OldValObj!=null);//open again, as it began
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
