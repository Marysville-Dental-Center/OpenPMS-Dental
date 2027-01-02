// An allergy or problem on the form whose name the practice's list lacks (owner, 2027-01-01): it goes in as "Other", in the patient's words, as when a form is imported by itself. The column Add to List, which is there when
// the form has such a name, starts empty; a tick in it adds the name to the list. Without "Other" in the list that is the only way to take it over, which Import says.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		private const int COL_ADD_TO_LIST=5;

		///<summary>Whether the row adds an allergy or problem under a name that the practice's list doesn't have, not even hidden.</summary>
		private bool IsUnlisted(ImportRow importRow) {
			if(importRow.ObjOther!=null) {
				return true;
			}
			if(importRow.TypeObj!=typeof(Allergy) && importRow.TypeObj!=typeof(Disease)) {
				return false;
			}
			string name=GetNameAdded(importRow);
			if(string.IsNullOrWhiteSpace(name)) {
				return false;
			}
			if(importRow.NameListed!=name) {//the grid is filled again with every click
				importRow.NameListed=name;
				importRow.IsListed=importRow.TypeObj==typeof(Allergy) ? _formImportRecords.GetAllergyDefForName(name)!=null : DiseaseDefs.GetForName(name)!=null;
			}
			return !importRow.IsListed;
		}

		///<summary>After the rows were made. What the form names, the list lacks, and the chart has as Other already is not added again: there is nothing to do, but a tick in Add to List puts that entry under its name.</summary>
		private void SetRowsUnderOther() {
			if(EFormCur==null) {
				foreach(ImportRow importRow in _listImportRows.Where(x => IsUnlisted(x)).ToList()) {
					importRow.ObjOther=FindOther(importRow.TypeObj,importRow.NameListed);
					importRow.DoImport=importRow.DoImport && importRow.ObjOther==null;
				}
				return;
			}
			foreach((Type type,string linkNone) in new[] { (typeof(Allergy),"allergiesNone"),(typeof(Disease),"problemsNone") }) {
				foreach(string name in HealthImportMatch.GetNamed(EFormCur.ListEFormFields,linkNone,isHiddenToo:true)) {
					if(type==typeof(Allergy) ? _formImportRecords.GetAllergyDefForName(name)!=null : DiseaseDefs.GetForName(name)!=null) {
						continue;
					}
					object objOther=FindOther(type,name);
					ImportRow importRow=objOther==null ? null : _listImportRows.Find(x => IsSameEntry(x.OldValObj,objOther));
					if(importRow==null) {
						continue;
					}
					importRow.ObjOther=objOther;
					importRow.NameListed=name;
					_listImportRows.RemoveAll(x => x.TypeObj==type && x.DoAdd && HealthImportMatch.IsSameName(x.NewValDisplay,name));//a box: only its name was looked for in the chart
				}
			}
		}

		///<summary>By their numbers: read from the database, each question makes the entries anew.</summary>
		private static bool IsSameEntry(object entry1,object entry2) {
			return (entry1 is Allergy allergy1 && entry2 is Allergy allergy2 && allergy1.AllergyNum==allergy2.AllergyNum) || (entry1 is Disease disease1 && entry2 is Disease disease2 && disease1.DiseaseNum==disease2.DiseaseNum);
		}

		///<summary>Whether the practice does not want unlisted names as Other (eForm Setup).</summary>
		private static bool IsOtherUnwanted(ImportRow importRow) {
			return importRow.TypeObj==typeof(Allergy) ? !EFormImport.IsAllergiesAsOther() : !EFormImport.IsProblemsAsOther();
		}

		///<summary>After SetRowsUnderOther: where the practice does not want unlisted names as Other, none is ticked by itself, typed or a box's, of an eForm or a sheet. Staff can tick it all the same.</summary>
		private void SetRowsUnwanted() {
			foreach(ImportRow importRow in _listImportRows.FindAll(x => x.ObjOther==null && x.WordsUnclear==null && IsUnlisted(x) && IsOtherUnwanted(x))) {
				importRow.DoImport=false;
				if(importRow.DoAdd) {
					importRow.ImpValDisplay=Lan.g(this,"(no match: tick to add as Other)");
				}
			}
		}

		///<summary>The names that are not ticked because the practice does not want them as Other: Import asks about them, so that none is overlooked.</summary>
		private List<string> GetNamesLeftOut() {
			return _listImportRows.FindAll(x => x.ObjOther==null && x.WordsUnclear==null && !x.DoImport && IsUnlisted(x) && IsOtherUnwanted(x)).ConvertAll(x => GetNameAdded(x));
		}

		///<summary>False when staff want to look at them again.</summary>
		private bool IsLeavingOutWanted() {
			List<string> listNames=GetNamesLeftOut();
			return listNames.Count==0 || MsgBox.Show(MsgBoxButtons.YesNo,Lan.g(this,"The practice's list does not have these names, and they are not ticked:")+" "+string.Join(", ",listNames)+".\r\n\r\n"
				+Lan.g(this,"Import without them?"));
		}

		///<summary>The patient's active entry that has this name as the words of Other; null for none.</summary>
		private object FindOther(Type type,string name) {
			if(type==typeof(Allergy)) {
				return HealthImportMatch.FindAllergies(_formImportRecords.GetAllergies(showInactive:false),_formImportRecords.GetAllergyDefs(),HealthImportMatch.OTHER)
					.Find(x => HealthImportMatch.IsSameName(x.Reaction,name));
			}
			return HealthImportMatch.FindProblems(_formImportRecords.GetDiseases(showActiveOnly:true),HealthImportMatch.OTHER).Find(x => HealthImportMatch.IsSameName(x.PatNote,name));
		}

		///<summary>The entries under Other whose names staff ticked for the list: each name goes into the list, and the entry becomes that one, without its words. False when it was refused, which the user has been told.
		///What is done is not done again when Import is pressed once more.</summary>
		private bool PutOthersInList() {
			foreach(ImportRow importRow in _listImportRows.FindAll(x => x.ObjOther!=null && x.IsDefToAdd)) {
				try {
					if(importRow.ObjOther is Allergy allergy) {
						AllergyDef allergyDef=AllergyDefs.GetForName(importRow.NameListed);
						if(allergyDef==null) {
							allergyDef=new AllergyDef { Description=TextFit.Start(importRow.NameListed,ColumnWidths.Get<AllergyDef>(nameof(AllergyDef.Description))) };
							AllergyDefs.Insert(allergyDef);
						}
						OtherEntryConverts.ConvertAllergy(allergy,allergy.Reaction,allergyDef,keepTextAsReaction:false,isMerge:false);
					}
					else if(importRow.ObjOther is Disease disease) {
						DiseaseDef diseaseDef=DiseaseDefs.GetForName(importRow.NameListed);
						if(diseaseDef==null) {
							diseaseDef=new DiseaseDef { DiseaseName=importRow.NameListed };
							DiseaseDefs.Insert(diseaseDef);
							DataValid.SetInvalid(InvalidType.Diseases);
						}
						OtherEntryConverts.ConvertProblem(disease,disease.PatNote,diseaseDef,keepTextAsNote:false,isMerge:false);
					}
				}
				catch(ApiException ex) {
					SetupListsL.ShowRefusal(ex);
					return false;
				}
				importRow.ObjOther=null;
				importRow.IsDefToAdd=false;
				importRow.DoImport=false;
			}
			return true;
		}

		private bool HasUnlisted() {
			return _listImportRows.Exists(x => IsUnlisted(x));
		}

		///<summary>What the Import Value says: also that a name goes in as Other.</summary>
		private string GetImpValShown(ImportRow importRow) {
			if(importRow.ObjOther!=null && importRow.IsDefToAdd) {
				return Lan.g(this,"(put under this name)")+" "+importRow.NameListed;
			}
			if(!importRow.DoImport || importRow.IsDefToAdd || !IsUnlisted(importRow)) {
				return importRow.ImpValDisplay;
			}
			return importRow.DoAdd ? Lan.g(this,"(add as Other)") : importRow.ImpValDisplay+" "+Lan.g(this,"(as Other)");
		}

		private void ToggleAddToList(ImportRow importRow) {
			if(!IsUnlisted(importRow)) {
				return;
			}
			importRow.IsDefToAdd=!importRow.IsDefToAdd;
			if(importRow.ObjOther!=null) {//it is in the chart: only the tick changes something
				importRow.DoImport=importRow.IsDefToAdd;
				importRow.DoRemove=false;
				importRow.ImpValDisplay=EFormCur!=null ? "" : importRow.ImpValDisplay;
			}
			else if(importRow.IsDefToAdd) {//whoever wants the name in the list wants it for the patient
				importRow.DoImport=true;
				SetEFormHealthDisplay(importRow);
			}
			FillGrid();
		}

		///<summary>False, which the user was told, when a name would go in as Other and the list has no Other. The import never adds one by itself.</summary>
		private bool IsOtherInLists() {
			List<string> listNames=new List<string>();
			void AddNames(Type type,bool isOtherInList) {
				if(!isOtherInList) {
					listNames.AddRange(_listImportRows.FindAll(x => x.TypeObj==type && x.DoImport && !x.IsDefToAdd && x.ObjOther==null && IsUnlisted(x)).Select(x => GetNameAdded(x)));
				}
			}
			AddNames(typeof(Allergy),_formImportRecords.GetAllergyDefForName(HealthImportMatch.OTHER)!=null);
			AddNames(typeof(Disease),DiseaseDefs.GetForName(HealthImportMatch.OTHER)!=null);
			if(listNames.Count==0) {
				return true;
			}
			SetupListsL.Tell(Lan.g(this,"The practice's list does not have these names, and no \"Other\" to put them under:")+" "+string.Join(", ",listNames)+".\r\n"
				+Lan.g(this,"Tick Add to List for each that the list is to have, or take away its Do Import."));
			return false;
		}
	}
}
