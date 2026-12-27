// The import window's rows of allergies, medications and problems: each stands for one row of the patient's chart (docs/specs/api-chart-clinical.md, section 9, bugs 106 to 115). What a form
// cannot tell apart is listed without a tick, for staff to choose.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormSheetImport {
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
