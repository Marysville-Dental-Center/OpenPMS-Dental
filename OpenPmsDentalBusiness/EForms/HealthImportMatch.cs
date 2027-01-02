// Which of a patient's allergies, problems and medications an answer on a form is about (docs/specs/api-chart-clinical.md, section 9, bugs 106 to 115): used by the import window and by an
// eForm that is imported by itself. When the form can't say which of several entries it means, none is stopped; the staff decide.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class HealthImportMatch {
		///<summary>The definition that several entries of a patient share; only their text tells them apart.</summary>
		public const string OTHER="Other";
		///<summary>What medicationpat.MedDescript holds.</summary>
		public const int MED_NAME_MAX=255;

		///<summary>Whether what was typed names what the patient has: a patient types "latex" for "Latex".</summary>
		public static bool IsSameName(string? name,string? nameTyped) {
			return string.Equals((name??"").Trim(),(nameTyped??"").Trim(),StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsSameText(string? text1,string? text2) {
			return IsSameName((text1??"").Replace("\r\n","\n"),(text2??"").Replace("\r\n","\n"));
		}

		///<summary>The patient's allergies of this name, whichever definition of the name they have: also one that is hidden, beside a visible one of the same name.
		///listAllergyDefs: every definition, also the hidden ones.</summary>
		public static List<Allergy> FindAllergies(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs,string? name) {
			return listAllergies.FindAll(x => IsSameName(listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description??"",name));
		}

		///<summary>Whether the patient has what was typed: by its name, or as the text of an "Other" entry when the practice's list does not have the name.</summary>
		public static bool HasTypedAllergy(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs,string name) {
			return FindAllergies(listAllergies,listAllergyDefs,name).Count>0
				|| (!listAllergyDefs.Exists(x => IsSameName(x.Description,name)) && FindAllergies(listAllergies,listAllergyDefs,OTHER).Exists(x => IsSameName(x.Reaction,name)));
		}

		///<summary>The same as FindAllergies, for problems.</summary>
		public static List<Disease> FindProblems(List<Disease> listDiseases,string? name) {
			return listDiseases.FindAll(x => IsSameName(DiseaseDefs.GetName(x.DiseaseDefNum),name));
		}

		public static bool HasTypedProblem(List<Disease> listDiseases,string name) {
			return FindProblems(listDiseases,name).Count>0
				|| (DiseaseDefs.GetForName(name)==null && FindProblems(listDiseases,OTHER).Exists(x => IsSameName(x.PatNote,name)));
		}

		///<summary>Whether the texts are of more than one entry.</summary>
		public static bool AreDifferent(IEnumerable<string?> texts) {
			List<string?> listTexts=texts.ToList();
			return listTexts.Exists(x => !IsSameText(x,listTexts[0]));
		}

		///<summary>A No to "Other" of a patient who has several different entries of it: nobody can tell which one it means.</summary>
		public static bool IsWhichUnknown(string? defName,IEnumerable<string?> texts) {
			return IsSameName(defName,OTHER) && AreDifferent(texts);
		}

		///<summary>Whether the box where a patient types names, separated by commas, can hold this one. EFormFiller leaves out what has a comma, so its absence says nothing.</summary>
		public static bool CanBeTyped(string? name) {
			return !string.IsNullOrWhiteSpace(name) && !name.Contains(',');
		}

		public static List<string> SplitTyped(string? typed) {
			return (typed??"").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="").ToList();
		}

		///<summary>What the patient typed as allergies (linkOther allergiesOther) or problems (problemsOther), from every field of the form with that link: the built-in Medical History has two for problems. A field that was hidden
		///holds only what was filled in from the chart: it counts when none showed, unless isHiddenToo is false. Null when there is none. Call EFormFields.SetIsHiddenConditFlags first.</summary>
		public static string? GetTyped(List<EFormField> listEFormFields,string linkOther,bool isHiddenToo=true) {
			List<EFormField> listTyped=listEFormFields.FindAll(x => x.DbLink==linkOther && !x.IsHiddenCondit);
			if(listTyped.Count==0 && isHiddenToo) {
				listTyped=listEFormFields.FindAll(x => x.DbLink==linkOther);
			}
			return listTyped.Count==0 ? null : listTyped.Count==1 ? listTyped[0].ValueString : string.Join(", ",listTyped.SelectMany(x => SplitTyped(x.ValueString)).Distinct(StringComparer.OrdinalIgnoreCase));
		}

		///<summary>What an eForm names as the patient's allergies (linkNone allergiesNone) or problems (problemsNone): the boxes with a check mark or a Yes, and what was typed.
		///isUnclearToo: also those whose answer staff have to read, for what the form's None would stop.</summary>
		public static List<string> GetNamed(List<EFormField> listEFormFields,string linkNone,bool isHiddenToo,bool isUnclearToo=false) {
			(string linkOne,string linkOther)=linkNone=="allergiesNone" ? ("allergy:","allergiesOther") : ("problem:","problemsOther");
			List<string> listNames=SplitTyped(GetTyped(listEFormFields,linkOther,isHiddenToo));
			foreach(EFormField eFormField in listEFormFields.FindAll(x => isHiddenToo || !x.IsHiddenCondit)) {
				if(eFormField.DbLink.StartsWith(linkOne,StringComparison.Ordinal) && (EFormImport.GetYesNo(eFormField)==true || (isUnclearToo && EFormYesNo.IsUnclear(eFormField)))) {
					listNames.Add(eFormField.DbLink.Substring(linkOne.Length));
				}
			}
			return listNames;
		}

		///<summary>Whether an eForm says both None and an entry of the same kind, or one that staff have to read. Then the entry counts, None stops nothing, and staff ask the patient.</summary>
		public static bool SaysBoth(List<EFormField> listEFormFields,string linkNone,bool isHiddenToo=false) {
			return listEFormFields.Exists(x => x.DbLink==linkNone && EFormYesNo.IsNone(x) && (isHiddenToo || !x.IsHiddenCondit)) && GetNamed(listEFormFields,linkNone,isHiddenToo,isUnclearToo:true).Count>0;
		}

		///<summary>Whether an entry of the chart is one of the names of GetNamed: by its definition's name, or an "Other" one by its text.</summary>
		public static bool IsNamed(List<string> listNamed,string? name,string? text) {
			return listNamed.Exists(x => IsSameName(x,name) || (IsSameName(name,OTHER) && IsSameName(x,text)));
		}

		///<summary>Whether the form is known to have shown the patient their own allergies and problems: EFormFiller puts them in every form that is filled in the program. A form that was filled on
		///another device or by another program does not say what it showed.</summary>
		public static bool IsFilledFromChart(EForm eForm) {
			return eForm.Status==EnumEFormStatus.None;
		}

		///<summary>Whether the form is known to have shown an entry of the chart, whose last change was at dateTStamp: not one that came, or was changed, after the form.</summary>
		public static bool WasShown(EForm eForm,DateTime dateTStamp) {
			return IsFilledFromChart(eForm) && dateTStamp<eForm.DateTimeShown.AddMinutes(1);//the form's own window keeps its time without the seconds
		}

		///<summary>The same for a medication. The list of a form can be set to begin empty; the filled form keeps the setting it was made with.</summary>
		public static bool WasShown(EForm eForm,EFormMedListLayout eFormMedListLayout,MedicationPat medicationPat) {
			return eFormMedListLayout.PrefillCol1 && WasShown(eForm,medicationPat.DateTStamp);
		}

		///<summary>Whether the typed box of the form (typed) lacks an entry of the chart that EFormFiller puts in it: name is the one of its definition, text what an "Other" entry is called. Not one with
		///a check box of its own (listChecks). It was erased only if the form had shown it (WasShown).</summary>
		public static bool IsNotTyped(string? typed,List<string> listChecks,string? name,string? text) {
			string? nameTyped=name==OTHER ? text : name;
			return CanBeTyped(nameTyped) && !listChecks.Exists(x => IsSameName(x,name)) && !SplitTyped(typed).Exists(x => IsSameName(x,nameTyped));
		}

		///<summary>Whether the name of a check box or a question also stands in the typed box. Then its empty check box does not stop it.</summary>
		public static bool IsTypedToo(string name,string? typed) {
			return SplitTyped(typed).Exists(x => IsSameName(x,name));
		}

		///<summary>What the form's own box or question of a typed name says (linkOne allergy: or problem:). Yes: the name is that one's, and not entered twice. No, chosen by the patient: the form contradicts itself (IsNoAndTyped).
		///Unclear: staff read it. Nothing, also for an empty check box, a question without an answer and one that was hidden: the typed name counts as any other.</summary>
		public static EnumEFormYesNo ReadOwnBox(List<EFormField> listEFormFields,string linkOne,string name) {
			List<EFormField> listBoxes=listEFormFields.FindAll(x => x.DbLink.StartsWith(linkOne,StringComparison.Ordinal) && IsSameName(x.DbLink.Substring(linkOne.Length),name));
			if(listBoxes.Exists(x => EFormYesNo.Read(x)==EnumEFormYesNo.Yes)) {
				return EnumEFormYesNo.Yes;
			}
			listBoxes.RemoveAll(x => x.IsHiddenCondit);
			return listBoxes.Exists(x => EFormYesNo.Read(x)==EnumEFormYesNo.Unclear) ? EnumEFormYesNo.Unclear
				: listBoxes.Exists(x => IsChosenNo(x)) ? EnumEFormYesNo.No : EnumEFormYesNo.Nothing;
		}

		///<summary>An empty check box is no answer that somebody chose.</summary>
		private static bool IsChosenNo(EFormField eFormField) {
			return EFormYesNo.Read(eFormField)==EnumEFormYesNo.No && !string.IsNullOrWhiteSpace(eFormField.ValueString);
		}

		public const string NO_AND_TYPED="No, and also names it under the others";

		///<summary>The patient answered No to this question and typed its name too: staff ask which is right, and nothing is stopped or added by it. To be asked before whether the chart has the name. typed: GetTyped.</summary>
		public static bool IsNoAndTyped(EFormField eFormField,string linkOne,string? typed) {
			return !eFormField.IsHiddenCondit && eFormField.DbLink.StartsWith(linkOne,StringComparison.Ordinal) && IsChosenNo(eFormField) && IsTypedToo(eFormField.DbLink.Substring(linkOne.Length),typed);
		}

		///<summary>Which entries of the form's medication list are about which of the patient's medications (name, note), in listMatches, in their order; and the medications the form adds, each
		///once. An entry goes with the medication of its name that has the same strength, else with the first of its name that has no entry yet. Two entries for one medication keep both
		///strengths.</summary>
		public static List<EFormMedMatch> MatchMeds(List<(string? name,string? note)> listMeds,List<EFormMed> listEFormMeds,out List<EFormMedMatch> listMatches) {
			List<EFormMedMatch> listMatchesPat=listMeds.Select(x => new EFormMedMatch { IsNameOnForm=listEFormMeds.Exists(y => IsSameName(y.MedName,x.name)) }).ToList();
			List<EFormMedMatch> listMatchesAdd=new List<EFormMedMatch>();
			List<EFormMed> listLeft=listEFormMeds.FindAll(x => !string.IsNullOrWhiteSpace(x.MedName));
			foreach(bool isSameStrength in new[] { true,false }) {
				foreach(EFormMed eFormMed in listLeft.ToList()) {
					int index=Enumerable.Range(0,listMeds.Count).Where(x => !listMatchesPat[x].IsOnForm && IsSameName(listMeds[x].name,eFormMed.MedName)
						&& (!isSameStrength || IsSameText(listMeds[x].note,eFormMed.StrengthFreq))).DefaultIfEmpty(-1).First();
					if(index>=0) {
						listMatchesPat[index].Add(eFormMed);
						listLeft.Remove(eFormMed);
					}
				}
			}
			foreach(EFormMed eFormMed in listLeft) {
				int index=listMeds.FindIndex(x => IsSameName(x.name,eFormMed.MedName));
				EFormMedMatch? match=index>=0 ? listMatchesPat[index] : listMatchesAdd.Find(x => IsSameName(x.MedName,eFormMed.MedName));
				if(match==null) {
					match=new EFormMedMatch { IsNameOnForm=true };
					listMatchesAdd.Add(match);
				}
				match.Add(eFormMed);
			}
			listMatches=listMatchesPat;
			return listMatchesAdd;
		}
	}

	///<summary>What an eForm's medication list says of one medication.</summary>
	public class EFormMedMatch {
		public string MedName="";
		///<summary>What the form has as its strength and frequency: none, one, or several different ones.</summary>
		public List<string> Strengths=new List<string>();
		///<summary>An entry of the form is about this one.</summary>
		public bool IsOnForm;
		///<summary>The form has an entry of this name, maybe about another medication of the same name.</summary>
		public bool IsNameOnForm;

		internal void Add(EFormMed eFormMed) {
			if(!IsOnForm) {
				MedName=eFormMed.MedName;
				IsOnForm=true;
			}
			if(!string.IsNullOrEmpty(eFormMed.StrengthFreq) && !Strengths.Exists(x => HealthImportMatch.IsSameName(x,eFormMed.StrengthFreq))) {
				Strengths.Add(eFormMed.StrengthFreq);
			}
		}

		public string GetDisplay() {
			return MedName+(Strengths.Count==0 ? "" : " ("+string.Join("; ",Strengths)+")");
		}

		public string GetNote(string prefix="") {
			return string.Join("\r\n",Strengths.Select(x => prefix+x));
		}
	}
}
