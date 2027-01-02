// RX-ALLERGIES (docs/specs/rx-allergies.md): the patient's active allergies for the windows of a prescription, and which of them a drug meets.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>One active allergy of the patient.</summary>
	public sealed class RxAllergy {
		///<summary>nameInList: in the practice's list of allergies. medication: the one that the list links to it, generic: what that is a brand of. Null for none.</summary>
		public RxAllergy(long allergyNum,string nameInList,string reaction,Medication? medication=null,Medication? generic=null) {
			AllergyNum=allergyNum;
			Name=nameInList.Trim();
			Reaction=reaction.Trim();
			Terms=new RxAllergyTerms();
			if(HealthImportMatch.IsSameName(Name,HealthImportMatch.OTHER)) {
				Terms.Add(Reaction);//the patient's own words say what it is
			}
			else {
				Terms.Add(Name);
			}
			foreach(Medication? medicationOf in new[] { medication,generic }) {
				if(medicationOf!=null) {
					Terms.Add(medicationOf.MedName,medicationOf.RxCui);
				}
			}
		}

		public long AllergyNum { get; }
		public string Name { get; }
		public string Reaction { get; }
		public RxAllergyTerms Terms { get; }
		///<summary>Entered by name that there is none, also as the words of "Other".</summary>
		public bool IsNoneByName => RxAllergyWords.IsNone(Name) || (HealthImportMatch.IsSameName(Name,HealthImportMatch.OTHER) && RxAllergyWords.IsNone(Reaction));

		///<summary>"Codeine (hives)". Never blank: an allergy is never left out.</summary>
		public string GetText() {
			string name=Name=="" ? Lans.g("Sheets","(an allergy without a name in the list)") : Name;
			return Reaction=="" ? name : name+" ("+Reaction+")";
		}
	}

	///<summary>An allergy that a drug meets. By a name of its own, or else because the drug is of the same family.</summary>
	public sealed class RxAllergyMet {
		///<summary>related: how the two belong together, "amoxicillin is a penicillin". "" when it met by name.</summary>
		public RxAllergyMet(RxAllergy rxAllergy,string related="") {
			RxAllergy=rxAllergy;
			Related=related;
		}

		public RxAllergy RxAllergy { get; }
		public string Related { get; }

		///<summary>Null when they have no approved family in common. Of several the smallest counts, which says most.</summary>
		public static RxAllergyMet? OfFamily(RxAllergy rxAllergy,RxAllergyTerms rxAllergyTermsDrug,IReadOnlyList<RxAllergyFamily> listFamilies) {
			RxAllergyFamily? rxAllergyFamily=listFamilies.Where(x => rxAllergy.Terms.SetWords.Overlaps(x.ListMembers) && rxAllergyTermsDrug.SetWords.Overlaps(x.ListMembers)).OrderBy(x => x.ListMembers.Count).FirstOrDefault();
			if(rxAllergyFamily==null) {
				return null;
			}
			string memberAllergy=rxAllergyFamily.ListMembers.First(x => rxAllergy.Terms.SetWords.Contains(x));
			string memberDrug=rxAllergyFamily.ListMembers.First(x => rxAllergyTermsDrug.SetWords.Contains(x));
			if(rxAllergyFamily.Say!="") {
				return new RxAllergyMet(rxAllergy,rxAllergyFamily.Say.Replace("{drug}",memberDrug).Replace("{allergy}",memberAllergy));
			}
			//"Penicillin is a penicillin" says nothing: then the allergy is the one that is told of.
			string member=RxAllergyWords.GetWords(rxAllergyFamily.OneOfThem).Contains(memberDrug) ? memberAllergy : memberDrug;
			return new RxAllergyMet(rxAllergy,string.Format(Lans.g("RxAllergies","{0} is {1}"),member,rxAllergyFamily.OneOfThem));
		}
	}

	public sealed class RxAllergies {
		private readonly bool _isNoneEntered;

		public RxAllergies(IEnumerable<RxAllergy> listAllergies,bool isNoneEntered) {
			List<RxAllergy> listAll=listAllergies.ToList();
			ListAllergies=listAll.FindAll(x => !x.IsNoneByName);
			_isNoneEntered=isNoneEntered || listAll.Exists(x => x.IsNoneByName);
		}

		///<summary>In the order of the chart, without an entry that says there is none.</summary>
		public IReadOnlyList<RxAllergy> ListAllergies { get; }

		///<summary>For tests only.</summary>
		public static Func<long,RxAllergies>? FuncReadOverride { get; set; }

		///<summary>As they are stored now. Throws ApiException when the OpenPMS API does not answer.</summary>
		public static RxAllergies Read(long patNum) {
			if(FuncReadOverride!=null) {
				return FuncReadOverride(patNum);
			}
			List<Allergy> listAllergies=Allergies.GetAll(patNum,showInactive:false).FindAll(x => x.StatusIsActive);
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
			long allergyDefNumNone=PrefC.GetLong(PrefName.AllergiesIndicateNone);
			bool IsNone(Allergy allergy) => allergyDefNumNone!=0 && allergy.AllergyDefNum==allergyDefNumNone;
			return new RxAllergies(listAllergies.FindAll(x => !IsNone(x)).ConvertAll(x => {
				AllergyDef? allergyDef=listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum);
				Medication? medication=GetMedication(allergyDef?.MedicationNum??0);
				return new RxAllergy(x.AllergyNum,allergyDef?.Description??"",x.Reaction??"",medication,GetMedication(medication?.GenericNum??0));
			}),listAllergies.Exists(IsNone));
		}

		private static Medication? GetMedication(long medicationNum) {
			return medicationNum==0 ? null : Medications.GetWhere(x => x.MedicationNum==medicationNum).FirstOrDefault();
		}

		///<summary>Each in a line, whole. Without any, whether that is known or nobody has entered anything.</summary>
		public string GetText() {
			if(ListAllergies.Count>0) {
				return string.Join("\r\n",ListAllergies.Select(x => x.GetText()));
			}
			return _isNoneEntered ? Lans.g("RxAllergies","No known allergies") : Lans.g("RxAllergies","Not recorded. Nobody has entered an allergy, or that there is none.");
		}

		///<summary>What the drug is called. rxCui: 0 when it is not known. listMedications: the practice's. A brand of it that stands whole in the drug's name counts with its generic one.</summary>
		public static RxAllergyTerms GetTermsOfDrug(string drug,long rxCui,IReadOnlyList<Medication> listMedications) {
			RxAllergyTerms rxAllergyTerms=new RxAllergyTerms();
			rxAllergyTerms.Add(drug,rxCui);
			HashSet<string> setWordsTyped=RxAllergyWords.GetWords(drug);
			foreach(Medication medication in listMedications) {
				HashSet<string> setWords=RxAllergyWords.GetWords(medication.MedName);
				if(!(setWords.Count>0 && setWords.IsSubsetOf(setWordsTyped)) && !(rxCui>0 && medication.RxCui==rxCui)) {
					continue;
				}
				rxAllergyTerms.Add(medication.MedName,medication.RxCui);
				Medication? generic=listMedications.FirstOrDefault(x => x.MedicationNum==medication.GenericNum && medication.GenericNum!=0);
				if(generic!=null) {
					rxAllergyTerms.Add(generic.MedName,generic.RxCui);
				}
			}
			return rxAllergyTerms;
		}

		///<summary>Those that the drug meets, in the order of the chart. None does not mean that the drug is safe.</summary>
		public List<RxAllergyMet> Find(RxAllergyTerms rxAllergyTermsDrug,IReadOnlyList<RxAllergyFamily> listFamilies) {
			List<RxAllergyMet> listMet=new List<RxAllergyMet>();
			foreach(RxAllergy rxAllergy in ListAllergies) {
				RxAllergyMet? rxAllergyMet=rxAllergy.Terms.IsMet(rxAllergyTermsDrug) ? new RxAllergyMet(rxAllergy) : RxAllergyMet.OfFamily(rxAllergy,rxAllergyTermsDrug,listFamilies);
				if(rxAllergyMet!=null) {
					listMet.Add(rxAllergyMet);
				}
			}
			return listMet;
		}

		///<summary>"Codeine 30 mg: this patient is allergic to Codeine (Hives). Prescribe it anyway?" Those by name come first, together; each related one has a sentence of its own:
		///"Amoxicillin 500 mg: this patient is allergic to Penicillin (Rash), and amoxicillin is a penicillin. Prescribe it anyway?"</summary>
		public static string GetQuestion(string drug,IReadOnlyList<RxAllergyMet> listMet) {
			List<string> listSaid=new List<string>();
			if(listMet.Any(x => x.Related=="")) {
				listSaid.Add(string.Join(" "+Lans.g("RxAllergies","and")+" ",listMet.Where(x => x.Related=="").Select(x => x.RxAllergy.GetText())));
			}
			listSaid.AddRange(listMet.Where(x => x.Related!="").Select(x => string.Format(Lans.g("RxAllergies","{0}, and {1}"),x.RxAllergy.GetText(),x.Related)));
			return string.Format(Lans.g("RxAllergies","{0}: this patient is allergic to {1}."),drug.Trim(),listSaid[0])
				+string.Concat(listSaid.Skip(1).Select(x => " "+string.Format(Lans.g("RxAllergies","This patient is also allergic to {0}."),x)))+" "+Lans.g("RxAllergies","Prescribe it anyway?");
		}
	}

	///<summary>What staff have answered in one window: each drug and allergy is asked about once.</summary>
	public sealed class RxAllergyQuestions {
		private readonly HashSet<(string drug,long allergyNum)> _setAnswered=new HashSet<(string,long)>();

		private static string GetKey(string drug) {
			return RxAllergyWords.GetWhole(drug);
		}

		///<summary>A rule of the practice's list has just named these allergies for the drug, and staff went on. One called "Other" is asked about all the same: a rule names only that word.</summary>
		public void SetSaid(RxAllergies rxAllergies,string drug,IReadOnlyCollection<string> listNamesInList) {
			foreach(RxAllergy rxAllergy in rxAllergies.ListAllergies.Where(x => x.Name!="" && !HealthImportMatch.IsSameName(x.Name,HealthImportMatch.OTHER) && listNamesInList.Any(y => HealthImportMatch.IsSameName(y,x.Name)))) {
				_setAnswered.Add((GetKey(drug),rxAllergy.AllergyNum));
			}
		}

		///<summary>Allergy.AllergyNum of those that are not asked about again for this drug.</summary>
		public List<long> GetAnswered(string drug) {
			return _setAnswered.Where(x => x.drug==GetKey(drug)).Select(x => x.allergyNum).OrderBy(x => x).ToList();
		}

		///<summary>False when staff said No. funcAsk: shows the question, true for Yes.</summary>
		public bool Ask(RxAllergies rxAllergies,string drug,RxAllergyTerms rxAllergyTermsDrug,Func<string,bool> funcAsk,IReadOnlyList<RxAllergyFamily>? listFamilies=null) {
			List<RxAllergyMet> listMet=rxAllergies.Find(rxAllergyTermsDrug,listFamilies??RxAllergyWords.ListFamilies).FindAll(x => !_setAnswered.Contains((GetKey(drug),x.RxAllergy.AllergyNum)));
			if(listMet.Count==0) {
				return true;
			}
			if(!funcAsk(RxAllergies.GetQuestion(drug,listMet))) {
				return false;
			}
			listMet.ForEach(x => _setAnswered.Add((GetKey(drug),x.RxAllergy.AllergyNum)));
			return true;
		}
	}
}
