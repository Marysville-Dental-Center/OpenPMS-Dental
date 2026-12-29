// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 3): which rules for clinical decisions (EHR triggers) hold when something is entered for a patient, and the text that says why. Without a database or a
// window: EhrTriggers brings the rules, what the patient has and the names of the codes. The cases are in tests/EhrTests/DecisionRuleCases.json.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>What the patient has now: the active problems and allergies, the medications not stopped, the lab results.</summary>
	public sealed class EhrTriggerPatient {
		///<summary>Null when it is not known: then no condition on the age is met.</summary>
		public int? Age { get; set; }
		public PatientGender Gender { get; set; }
		public List<DiseaseDef> ListDiseaseDefs { get; set; }=new List<DiseaseDef>();
		public List<MedicationPat> ListMedicationPats { get; set; }=new List<MedicationPat>();
		public List<AllergyDef> ListAllergyDefs { get; set; }=new List<AllergyDef>();
		public List<EhrLabResult> ListEhrLabResults { get; set; }=new List<EhrLabResult>();
	}

	///<summary>The names of codes; each gives null for one that is not in its list, as when the practice did not import it.</summary>
	public sealed class EhrTriggerNames {
		public Func<string,string?> FuncGetIcd9 { get; set; }=_ => null;
		public Func<string,string?> FuncGetIcd10 { get; set; }=_ => null;
		public Func<string,string?> FuncGetSnomed { get; set; }=_ => null;
		public Func<string,string?> FuncGetRxNorm { get; set; }=_ => null;
		///<summary>The short name.</summary>
		public Func<string,string?> FuncGetLoinc { get; set; }=_ => null;
		public Func<long,Medication?> FuncGetMedication { get; set; }=_ => null;
	}

	///<summary>A rule that holds.</summary>
	public sealed class EhrTriggerMatch {
		public EhrTrigger EhrTrigger { get; }
		///<summary>The rule's description, and a line for each condition that is met.</summary>
		public string Message { get; }
		///<summary>What met it: DiseaseDef, MedicationPat, AllergyDef, EhrLabResult, Vitalsign, or a text for the age and the gender. For a rule that one condition is enough for, what was entered.</summary>
		public List<object> ListObjects { get; }

		public EhrTriggerMatch(EhrTrigger ehrTrigger,string message,List<object> listObjects) {
			EhrTrigger=ehrTrigger;
			Message=message;
			ListObjects=listObjects;
		}
	}

	public static class EhrTriggerMatcher {
		private const string AGE="Demographic - Age";
		private const string GENDER="Demographic - Gender";
		private static readonly Regex _regexCondition=new Regex(@"^(<=|>=|<|>|=)(\d+(?:\.\d+)?)%?$",RegexOptions.Compiled|RegexOptions.CultureInvariant);

		///<summary>A condition on the patient or on a vital sign, and whether it is met.</summary>
		private readonly struct Condition {
			public string Kind { get; }
			///<summary>As the rule has it: "age,>=18".</summary>
			public string Text { get; }
			public bool IsMet { get; }

			public Condition(string kind,string text,bool isMet) {
				Kind=kind;
				Text=text;
				IsMet=isMet;
			}
		}

		///<summary>The rules that what is entered concerns and that hold: first those that one condition is enough for, then the others, each in the order given. entered: DiseaseDef, Medication, RxNorm, AllergyDef,
		///EhrLabResult, Vitalsign or Patient, and ICD9, Icd10, Snomed or Cvx for a code alone. isNew: it is being added and may not be among what the patient has yet, so it counts as the patient's. What is only
		///changed is not new: whether the patient still has it, ehrTriggerPatient says.</summary>
		public static List<EhrTriggerMatch> Match(object entered,bool isNew,IEnumerable<EhrTrigger> enumerableEhrTriggers,EhrTriggerPatient ehrTriggerPatient,EhrTriggerNames ehrTriggerNames) {
			if(isNew) {
				ehrTriggerPatient=WithEntered(entered,ehrTriggerPatient);
			}
			List<EhrTriggerMatch> listOne=new List<EhrTriggerMatch>();
			List<EhrTriggerMatch> listOthers=new List<EhrTriggerMatch>();
			foreach(EhrTrigger ehrTrigger in enumerableEhrTriggers.Where(x => IsConcerned(entered,x,ehrTriggerPatient))) {
				if(ehrTrigger.Cardinality==MatchCardinality.One) {
					listOne.Add(new EhrTriggerMatch(ehrTrigger,ehrTrigger.Description+":\r\n"+GetTextOfEntered(entered,ehrTrigger,ehrTriggerPatient,ehrTriggerNames),new List<object> { entered }));
				}
				else if(MatchSeveral(entered,ehrTrigger,ehrTriggerPatient,ehrTriggerNames) is EhrTriggerMatch ehrTriggerMatch) {
					listOthers.Add(ehrTriggerMatch);
				}
			}
			return listOne.Concat(listOthers).ToList();
		}

		#region What is entered
		private static EhrTriggerPatient WithEntered(object entered,EhrTriggerPatient patient) {
			EhrTriggerPatient patientWith=new EhrTriggerPatient { Age=patient.Age,Gender=patient.Gender,ListDiseaseDefs=patient.ListDiseaseDefs.ToList(),ListMedicationPats=patient.ListMedicationPats.ToList(),
				ListAllergyDefs=patient.ListAllergyDefs.ToList(),ListEhrLabResults=patient.ListEhrLabResults.ToList() };
			switch(entered) {//what is there already counts once
				case DiseaseDef diseaseDef when !patient.ListDiseaseDefs.Any(x => x.DiseaseDefNum==diseaseDef.DiseaseDefNum):
					patientWith.ListDiseaseDefs.Add(diseaseDef);
					break;
				case Medication medication when !patient.ListMedicationPats.Any(x => x.MedicationNum==medication.MedicationNum):
					patientWith.ListMedicationPats.Add(new MedicationPat { MedicationNum=medication.MedicationNum,RxCui=medication.RxCui,MedDescript=medication.MedName });
					break;
				case RxNorm rxNorm when long.TryParse(rxNorm.RxCui,NumberStyles.None,CultureInfo.InvariantCulture,out long rxCui) && !patient.ListMedicationPats.Any(x => x.RxCui==rxCui):
					patientWith.ListMedicationPats.Add(new MedicationPat { RxCui=rxCui,MedDescript=rxNorm.Description });
					break;
				case AllergyDef allergyDef when !patient.ListAllergyDefs.Any(x => x.AllergyDefNum==allergyDef.AllergyDefNum):
					patientWith.ListAllergyDefs.Add(allergyDef);
					break;
				case EhrLabResult ehrLabResult when !patient.ListEhrLabResults.Any(x => ReferenceEquals(x,ehrLabResult) || (ehrLabResult.EhrLabResultNum!=0 && x.EhrLabResultNum==ehrLabResult.EhrLabResultNum)):
					patientWith.ListEhrLabResults.Add(ehrLabResult);
					break;
			}
			return patientWith;
		}

		private static bool IsConcerned(object entered,EhrTrigger ehrTrigger,EhrTriggerPatient ehrTriggerPatient) {
			return entered switch {
				DiseaseDef diseaseDef => HasProblem(ehrTrigger,diseaseDef),
				ICD9 icd9 => Has(ehrTrigger.ProblemIcd9List,icd9.ICD9Code),
				Icd10 icd10 => Has(ehrTrigger.ProblemIcd10List,icd10.Icd10Code),
				Snomed snomed => Has(ehrTrigger.ProblemSnomedList,snomed.SnomedCode),
				Medication medication => Has(ehrTrigger.MedicationNumList,ToText(medication.MedicationNum)) || (medication.RxCui!=0 && Has(ehrTrigger.RxCuiList,ToText(medication.RxCui))),
				RxNorm rxNorm => Has(ehrTrigger.RxCuiList,rxNorm.RxCui),
				Cvx cvx => Has(ehrTrigger.CvxList,cvx.CvxCode),
				AllergyDef allergyDef => Has(ehrTrigger.AllergyDefNumList,ToText(allergyDef.AllergyDefNum)),
				EhrLabResult ehrLabResult => GetLoincMet(ehrTrigger,ehrLabResult)!=null,
				Vitalsign vitalsign => GetGroupsMet(GetConditions(ehrTrigger,vitalsign)).Count>0,
				Patient _ => GetGroupsMet(GetConditions(ehrTrigger,ehrTriggerPatient)).Count>0,
				_ => false,
			};
		}

		///<summary>A line for what was entered.</summary>
		private static string GetTextOfEntered(object entered,EhrTrigger ehrTrigger,EhrTriggerPatient ehrTriggerPatient,EhrTriggerNames names) {
			switch(entered) {
				case DiseaseDef diseaseDef:
					string text="";
					foreach((string code,string system,Func<string,string?> funcGetName) in new[] { (diseaseDef.ICD9Code,"Icd9",names.FuncGetIcd9),(diseaseDef.Icd10Code,"Icd10",names.FuncGetIcd10),
						(diseaseDef.SnomedCode,"Snomed",names.FuncGetSnomed) })
					{
						if(!string.IsNullOrEmpty(code) && funcGetName(code) is string name) {
							text+="  -"+code+"("+system+")  "+name+"\r\n";
						}
					}
					return text=="" ? "  -(Problem Def) "+diseaseDef.DiseaseName+"\r\n" : text;
				case ICD9 icd9:
					return "  -(ICD9) "+icd9.Description+"\r\n";
				case Icd10 icd10:
					return "  -(Icd10) "+icd10.Description+"\r\n";
				case Snomed snomed:
					return "  -(Snomed) "+snomed.Description+"\r\n";
				case Medication medication:
					return GetTextOfMedication(medication.MedName,medication.RxCui,names);
				case RxNorm rxNorm:
					return "  - "+rxNorm.Description+"(RxCui:"+rxNorm.RxCui+")\r\n";
				case Cvx cvx:
					return "  -(Cvx) "+cvx.Description+"\r\n";
				case AllergyDef allergyDef:
					return GetTextOfAllergy(allergyDef);
				case EhrLabResult ehrLabResult:
					return GetTextOfLabResult(ehrTrigger,ehrLabResult,names);
				case Vitalsign vitalsign:
					return GetTextOfConditions("Vitalsign",GetGroupsMet(GetConditions(ehrTrigger,vitalsign)));
				default:
					return GetTextOfConditions("Demographic",GetGroupsMet(GetConditions(ehrTrigger,ehrTriggerPatient)));
			}
		}
		#endregion What is entered

		#region A rule that needs more than one condition
		///<summary>Null when it does not hold.</summary>
		private static EhrTriggerMatch? MatchSeveral(object entered,EhrTrigger ehrTrigger,EhrTriggerPatient patient,EhrTriggerNames names) {
			List<object> listObjects=new List<object>();
			string text="";
			foreach(DiseaseDef diseaseDef in patient.ListDiseaseDefs.Where(x => HasProblem(ehrTrigger,x))) {
				listObjects.Add(diseaseDef);
				text+=GetTextOfProblem(ehrTrigger,diseaseDef,names);
			}
			foreach(MedicationPat medicationPat in patient.ListMedicationPats.Where(x => HasMedication(ehrTrigger,x))) {
				listObjects.Add(medicationPat);
				Medication? medication=medicationPat.MedicationNum==0 ? null : names.FuncGetMedication(medicationPat.MedicationNum);
				text+=GetTextOfMedication(medication?.MedName??medicationPat.MedDescript??"",medication?.RxCui??medicationPat.RxCui,names);
			}
			foreach(AllergyDef allergyDef in patient.ListAllergyDefs.Where(x => Has(ehrTrigger.AllergyDefNumList,ToText(x.AllergyDefNum)))) {
				listObjects.Add(allergyDef);
				text+=GetTextOfAllergy(allergyDef);
			}
			List<Condition> listConditions=GetConditions(ehrTrigger,patient);
			List<Condition> listConditionsMet=GetGroupsMet(listConditions);
			if(listConditionsMet.Any(x => x.Kind=="age")) {
				listObjects.Add(AGE);//all conditions on the age together are one
			}
			listObjects.AddRange(listConditionsMet.Where(x => x.Kind=="gender").Select(_ => (object)GENDER));
			text+=GetTextOfConditions("Demographic",listConditionsMet);
			foreach(EhrLabResult ehrLabResult in patient.ListEhrLabResults.Where(x => GetLoincMet(ehrTrigger,x)!=null)) {
				listObjects.Add(ehrLabResult);
				text+=GetTextOfLabResult(ehrTrigger,ehrLabResult,names);
			}
			List<Condition> listConditionsVital=GetConditions(ehrTrigger,entered as Vitalsign);
			if(entered is Vitalsign vitalsign) {
				List<Condition> listConditionsVitalMet=GetGroupsMet(listConditionsVital);
				listObjects.AddRange(listConditionsVitalMet.Select(x => x.Kind).Distinct().Select(_ => (object)vitalsign));//all conditions on the height together are one, and so on
				text+=GetTextOfConditions("Vitalsign",listConditionsVitalMet);
			}
			bool isMet=ehrTrigger.Cardinality switch {
				MatchCardinality.TwoOrMore => listObjects.Count>=2,
				MatchCardinality.OneOfEachCategory => IsOneOfEachCategory(ehrTrigger,listObjects),
				_ => IsAll(ehrTrigger,patient,listConditions,listConditionsVital),
			};
			return isMet ? new EhrTriggerMatch(ehrTrigger,ehrTrigger.Description+":\r\n"+text,listObjects) : null;
		}

		///<summary>Every code, every record and every condition that the rule names. A vital sign counts only while it is entered.</summary>
		private static bool IsAll(EhrTrigger ehrTrigger,EhrTriggerPatient patient,List<Condition> listConditions,List<Condition> listConditionsVital) {
			return Split(ehrTrigger.ProblemDefNumList).All(x => patient.ListDiseaseDefs.Any(y => ToText(y.DiseaseDefNum)==x))
				&& Split(ehrTrigger.ProblemIcd9List).All(x => patient.ListDiseaseDefs.Any(y => IsSame(y.ICD9Code,x)))
				&& Split(ehrTrigger.ProblemIcd10List).All(x => patient.ListDiseaseDefs.Any(y => IsSame(y.Icd10Code,x)))
				&& Split(ehrTrigger.ProblemSnomedList).All(x => patient.ListDiseaseDefs.Any(y => IsSame(y.SnomedCode,x)))
				&& Split(ehrTrigger.MedicationNumList).All(x => patient.ListMedicationPats.Any(y => ToText(y.MedicationNum)==x))
				&& Split(ehrTrigger.RxCuiList).All(x => patient.ListMedicationPats.Any(y => ToText(y.RxCui)==x))
				&& Split(ehrTrigger.AllergyDefNumList).All(x => patient.ListAllergyDefs.Any(y => ToText(y.AllergyDefNum)==x))
				&& Split(ehrTrigger.LabLoincList).All(x => patient.ListEhrLabResults.Any(y => IsSame(y.ObservationIdentifierID,x) || IsSame(y.ObservationIdentifierIDAlt,x)))
				&& listConditions.All(x => x.IsMet) && listConditionsVital.All(x => x.IsMet);
		}

		private static bool IsOneOfEachCategory(EhrTrigger ehrTrigger,List<object> listObjects) {
			bool HasAny(params string[] arrayLists) => arrayLists.Any(x => Split(x).Length>0);
			return (!HasAny(ehrTrigger.ProblemDefNumList,ehrTrigger.ProblemIcd9List,ehrTrigger.ProblemIcd10List,ehrTrigger.ProblemSnomedList) || listObjects.Any(x => x is DiseaseDef))
				&& (!HasAny(ehrTrigger.MedicationNumList,ehrTrigger.RxCuiList,ehrTrigger.CvxList) || listObjects.Any(x => x is MedicationPat))
				&& (!HasAny(ehrTrigger.AllergyDefNumList) || listObjects.Any(x => x is AllergyDef))
				&& (!HasAny(ehrTrigger.LabLoincList) || listObjects.Any(x => x is EhrLabResult))
				&& (!HasAny(ehrTrigger.DemographicsList) || listObjects.Any(x => x is string))
				&& (!HasAny(ehrTrigger.VitalLoincList) || listObjects.Any(x => x is Vitalsign));
		}
		#endregion A rule that needs more than one condition

		#region Conditions on the patient and on vital signs
		///<summary>On the patient: "age,>=3" and "gender,female,unknown".</summary>
		private static List<Condition> GetConditions(EhrTrigger ehrTrigger,EhrTriggerPatient patient) {
			return Split(ehrTrigger.DemographicsList).Select(x => {
				string[] arrayParts=x.Split(',');
				string kind=arrayParts[0].ToLowerInvariant();
				return new Condition(kind,x,kind switch {
					"age" => patient.Age!=null && IsMet(x,patient.Age.Value),
					"gender" => arrayParts.Skip(1).Any(y => y.Equals(patient.Gender.ToString(),StringComparison.OrdinalIgnoreCase)),
					_ => false,
				});
			}).ToList();
		}

		///<summary>On the vital signs that are entered: "height,>60", "weight,&lt;=200.5", "BMI,&lt;27.0%". One that was not taken is 0 and meets nothing. Null: none are entered, and no condition is met.</summary>
		private static List<Condition> GetConditions(EhrTrigger ehrTrigger,Vitalsign? vitalsign) {
			return Split(ehrTrigger.VitalLoincList).Select(x => {
				string kind=x.Split(',')[0].ToLowerInvariant();
				float value=vitalsign==null ? 0 : kind switch {
					"height" => vitalsign.Height,
					"weight" => vitalsign.Weight,
					"bmi" => Vitalsigns.CalcBMI(vitalsign.Weight,vitalsign.Height),
					_ => 0,
				};
				return new Condition(kind,x,value>0 && IsMet(x,Convert.ToDecimal(value)));//150.3 as it was typed, not the nearest float
			}).ToList();
		}

		private static bool IsMet(string condition,decimal value) {
			Match match=_regexCondition.Match(condition.Substring(condition.IndexOf(',')+1));
			if(!match.Success) {
				return false;
			}
			decimal limit=decimal.Parse(match.Groups[2].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture);
			return match.Groups[1].Value switch {
				"<=" => value<=limit,
				">=" => value>=limit,
				"<" => value<limit,
				">" => value>limit,
				_ => value==limit,
			};
		}

		///<summary>The conditions that count: those on one thing, as the age from and to, only when all of them are met. Each on the gender is one of its own.</summary>
		private static List<Condition> GetGroupsMet(List<Condition> listConditions) {
			return listConditions.FindAll(x => x.IsMet && (x.Kind=="gender" || listConditions.TrueForAll(y => y.Kind!=x.Kind || y.IsMet)));
		}

		private static string GetTextOfConditions(string what,List<Condition> listConditions) {
			return string.Concat(listConditions.Select(x => "  -("+what+") "+x.Text+"\r\n"));
		}
		#endregion Conditions on the patient and on vital signs

		#region Records and their texts
		private static bool HasProblem(EhrTrigger ehrTrigger,DiseaseDef diseaseDef) {
			return Has(ehrTrigger.ProblemDefNumList,ToText(diseaseDef.DiseaseDefNum)) || Has(ehrTrigger.ProblemIcd9List,diseaseDef.ICD9Code) || Has(ehrTrigger.ProblemIcd10List,diseaseDef.Icd10Code)
				|| Has(ehrTrigger.ProblemSnomedList,diseaseDef.SnomedCode);
		}

		private static bool HasMedication(EhrTrigger ehrTrigger,MedicationPat medicationPat) {
			return Has(ehrTrigger.MedicationNumList,ToText(medicationPat.MedicationNum)) || (medicationPat.RxCui!=0 && Has(ehrTrigger.RxCuiList,ToText(medicationPat.RxCui)));
		}

		///<summary>By the first of its codes that the rule names. The problem's own name when the code is not in its list.</summary>
		private static string GetTextOfProblem(EhrTrigger ehrTrigger,DiseaseDef diseaseDef,EhrTriggerNames names) {
			if(Has(ehrTrigger.ProblemIcd9List,diseaseDef.ICD9Code)) {
				return "  -(ICD9) "+(names.FuncGetIcd9(diseaseDef.ICD9Code)??diseaseDef.DiseaseName)+"\r\n";
			}
			if(Has(ehrTrigger.ProblemIcd10List,diseaseDef.Icd10Code)) {
				return "  -(Icd10) "+(names.FuncGetIcd10(diseaseDef.Icd10Code)??diseaseDef.DiseaseName)+"\r\n";
			}
			if(Has(ehrTrigger.ProblemSnomedList,diseaseDef.SnomedCode)) {
				return "  -(Snomed) "+(names.FuncGetSnomed(diseaseDef.SnomedCode)??diseaseDef.DiseaseName)+"\r\n";
			}
			return "  -(Problem Def) "+diseaseDef.DiseaseName+"\r\n";
		}

		private static string GetTextOfMedication(string medName,long rxCui,EhrTriggerNames names) {
			string? nameRxNorm=rxCui==0 ? null : names.FuncGetRxNorm(ToText(rxCui));
			return "  - "+(medName=="" ? nameRxNorm??"" : medName)+(nameRxNorm==null ? "" : " (RxCui:"+ToText(rxCui)+")")+"\r\n";
		}

		private static string GetTextOfAllergy(AllergyDef allergyDef) {
			return "  -(Allergy) "+allergyDef.Description+"\r\n";
		}

		///<summary>Which of the two codes of the result the rule names. Null for none.</summary>
		private static string? GetLoincMet(EhrTrigger ehrTrigger,EhrLabResult ehrLabResult) {
			return new[] { ehrLabResult.ObservationIdentifierID,ehrLabResult.ObservationIdentifierIDAlt }.FirstOrDefault(x => Has(ehrTrigger.LabLoincList,x));
		}

		///<summary>By the code that the rule names: its short name, else what the laboratory wrote, else the code.</summary>
		private static string GetTextOfLabResult(EhrTrigger ehrTrigger,EhrLabResult ehrLabResult,EhrTriggerNames names) {
			string loinc=GetLoincMet(ehrTrigger,ehrLabResult)??"";
			string? name=new[] { names.FuncGetLoinc(loinc),ehrLabResult.ObservationIdentifierText,ehrLabResult.ObservationIdentifierTextAlt,ehrLabResult.ObservationIdentifierTextOriginal }
				.FirstOrDefault(x => !string.IsNullOrEmpty(x));
			return "  -(LOINC) "+(name??loinc)+"\r\n";
		}
		#endregion Records and their texts

		#region Lists of codes
		///<summary>They are stored as " 111  222 ".</summary>
		private static string[] Split(string? list) {
			return (list??"").Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries);
		}

		///<summary>Never for an empty code.</summary>
		private static bool Has(string? list,string? code) {
			return !string.IsNullOrEmpty(code) && Split(list).Any(x => IsSame(x,code));
		}

		private static bool IsSame(string? code1,string? code2) {
			return string.Equals(code1,code2,StringComparison.OrdinalIgnoreCase);
		}

		private static string ToText(long num) {
			return num.ToString(CultureInfo.InvariantCulture);
		}
		#endregion Lists of codes
	}
}
