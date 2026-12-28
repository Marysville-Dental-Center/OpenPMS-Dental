// Whether the name of an allergy, medication or problem on a form looks almost like another one (docs/specs/api-chart-clinical.md, 4.18), so that staff see that something may be entered twice.
// A hint only: two different medicines can look alike, and nothing is ever taken to be the same because of it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	public static class NameLikeness {
		///<summary>A shorter word, or one with a digit in it, must be the same: "Vitamin D" and "Vitamin E", "B6" and "B12" are no misspellings.</summary>
		private const int LETTERS_MIN=5;
		private const int LETTERS_PER_DIFFERENCE=3;
		private const int DIFFERENCES_MAX=3;
		///<summary>A shorter name is not looked for in longer ones.</summary>
		private const int LETTERS_MIN_PART=3;
		///<summary>More names than this at one row help nobody.</summary>
		private const int NAMES_MAX=3;
		private const string NUMBER=@"(?<![\p{L}\d])\d+(?:[.,/-]\d+)*";
		private const string UNIT=@"\s*(?:%|(?:mcg|mg|ug|g|kg|ml|l|units?|iu|meq|mmol)(?:\s*/\s*\d*\s*(?:ml|mg|mcg|g|l|hr?|day|dose))?(?![\p{L}\d]))";
		private static readonly Regex _regexStrength=new Regex(NUMBER+UNIT,RegexOptions.CultureInvariant);
		private static readonly Regex _regexStrengthOrNumber=new Regex(NUMBER+"(?:"+UNIT+@"|(?![\p{L}\d]))",RegexOptions.CultureInvariant);

		///<summary>Whether the names are written almost alike, or one is a part of the other ("Penicillin" and "Penicillin V Potassium"). False for the same name in any case (HealthImportMatch.IsSameName): that one is known. isMedication: a bare number is a strength
		///too ("Ibuprofen 200"); of a problem it is part of the name ("Type 2 diabetes").</summary>
		public static bool IsAlmostSame(string? name1,string? name2,bool isMedication) {
			if(string.IsNullOrWhiteSpace(name1) || string.IsNullOrWhiteSpace(name2) || HealthImportMatch.IsSameName(name1,name2)) {
				return false;
			}
			string letters1=string.Concat(GetWords(name1!));
			if(letters1!="" && letters1==string.Concat(GetWords(name2!))) {
				return true;//only spaces, punctuation or accents differ
			}
			List<string> listWords1=GetWords(RemoveStrengths(name1!,isMedication));
			List<string> listWords2=GetWords(RemoveStrengths(name2!,isMedication));
			if(listWords1.Count==0 || listWords2.Count==0) {
				return false;
			}
			if(listWords1.Count!=listWords2.Count) {
				return IsAlmostSameWord(string.Concat(listWords1),string.Concat(listWords2)) || IsPart(listWords1,listWords2) || IsPart(listWords2,listWords1);
			}
			return Enumerable.Range(0,listWords1.Count).All(x => IsAlmostSameWord(listWords1[x],listWords2[x]));
		}

		///<summary>The names of the list that are written almost like this one, the nearest first, each once.</summary>
		public static List<string> Find(string? name,IEnumerable<string?> listNames,bool isMedication) {
			return listNames.Where(x => IsAlmostSame(name,x,isMedication)).Select(x => x!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(x => CountDifferences(Fold(name!),Fold(x))).ThenBy(x => x,StringComparer.OrdinalIgnoreCase).Take(NAMES_MAX).ToList();
		}

		///<summary>What to say of a name that is added: which of the patient's own entries (listNamesPat), of those that were stopped (listNamesInactive) and of the practice's list (listNamesList)
		///look almost like it. The list is only looked at when it does not have the name itself. Blank when there is nothing to point out.</summary>
		public static string GetHint(string? name,List<string> listNamesPat,List<string> listNamesInactive,List<string> listNamesList,bool isMedication) {
			bool IsIn(List<string> listNames,string? nameFind) => listNames.Exists(x => HealthImportMatch.IsSameName(x,nameFind));
			List<string> listSame=Find(name,listNamesPat,isMedication);
			List<string> listSameInactive=Find(name,listNamesInactive.Where(x => !IsIn(listNamesPat,x)),isMedication);
			List<string> listSameInList=new List<string>();
			if(!IsIn(listNamesList,name)) {
				listSameInList=Find(name,listNamesList.Where(x => !IsIn(listNamesPat,x) && !IsIn(listNamesInactive,x)),isMedication);
			}
			List<string> listTexts=new List<string>();
			if(!string.IsNullOrWhiteSpace(name) && IsIn(listNamesInactive,name) && !IsIn(listNamesPat,name)) {
				listTexts.Add(Lans.g("EFormImport","The patient has it as inactive."));
			}
			if(listSame.Count>0) {
				listTexts.Add(string.Format(Lans.g("EFormImport","Looks almost like {0}, which the patient has."),GetQuoted(listSame)));
			}
			if(listSameInactive.Count>0) {
				listTexts.Add(string.Format(Lans.g("EFormImport","Looks almost like {0}, which the patient has as inactive."),GetQuoted(listSameInactive)));
			}
			if(listSameInList.Count>0) {
				listTexts.Add(string.Format(Lans.g("EFormImport","Looks almost like {0} in the list."),GetQuoted(listSameInList)));
			}
			return string.Join(" ",listTexts);
		}

		#region Names
		///<summary>What each of the patient's allergies is called: one entered as "Other" by its text.</summary>
		public static List<string> GetNames(List<Allergy> listAllergies,List<AllergyDef> listAllergyDefs) {
			return listAllergies.ConvertAll(x => GetName(listAllergyDefs.Find(y => y.AllergyDefNum==x.AllergyDefNum)?.Description,x.Reaction));
		}

		///<summary>The same for problems.</summary>
		public static List<string> GetNames(List<Disease> listDiseases) {
			return listDiseases.ConvertAll(x => GetName(DiseaseDefs.GetName(x.DiseaseDefNum),x.PatNote));
		}

		///<summary>The same for medications: one that is not from the list has its name as text.</summary>
		public static List<string> GetNames(List<MedicationPat> listMedicationPats) {
			return listMedicationPats.ConvertAll(x => Medications.GetMedication(x.MedicationNum)?.MedName??x.MedDescript??"");
		}

		private static string GetName(string? name,string? text) {
			return (HealthImportMatch.IsSameName(name,HealthImportMatch.OTHER) ? text : name)??"";
		}

		public static List<string> GetListNames(List<AllergyDef> listAllergyDefs) {
			return listAllergyDefs.Where(x => !x.IsHidden).Select(x => x.Description??"").ToList();
		}

		public static List<string> GetListNamesProblems() {
			return DiseaseDefs.GetDeepCopy(isShort:true).ConvertAll(x => x.DiseaseName??"");
		}

		public static List<string> GetListNamesMeds() {
			return Medications.GetWhere(x => !x.IsHidden).ConvertAll(x => x.MedName??"");
		}
		#endregion Names

		private static string GetQuoted(List<string> listNames) {
			return string.Join(", ",listNames.Select(x => "\""+x+"\""));
		}

		private static string RemoveStrengths(string name,bool isMedication) {
			return (isMedication ? _regexStrengthOrNumber : _regexStrength).Replace(Fold(name)," ");
		}

		///<summary>Small letters without accents.</summary>
		private static string Fold(string name) {
			return new string(string.Concat(name.Where(x => !char.IsSurrogate(x))).Normalize(NormalizationForm.FormD).Where(x => CharUnicodeInfo.GetUnicodeCategory(x)!=UnicodeCategory.NonSpacingMark).ToArray())
				.Normalize(NormalizationForm.FormC).ToLowerInvariant();
		}

		private static List<string> GetWords(string name) {
			return new string(Fold(name).Select(x => char.IsLetterOrDigit(x) ? x : ' ').ToArray()).Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).ToList();
		}

		///<summary>Whether the words of the shorter name stand together in the longer one. "Other" is no name.</summary>
		private static bool IsPart(List<string> listWordsPart,List<string> listWords) {
			string letters=string.Concat(listWordsPart);
			if(listWordsPart.Count>=listWords.Count || letters.Length<LETTERS_MIN_PART || !letters.Any(char.IsLetter) || HealthImportMatch.IsSameName(letters,HealthImportMatch.OTHER)) {
				return false;
			}
			return Enumerable.Range(0,listWords.Count-listWordsPart.Count+1).Any(x => listWords.Skip(x).Take(listWordsPart.Count).SequenceEqual(listWordsPart));
		}

		private static bool IsAlmostSameWord(string word1,string word2) {
			if(word1==word2) {
				return true;
			}
			int length=Math.Min(word1.Length,word2.Length);
			if(length<LETTERS_MIN || word1.Any(char.IsDigit) || word2.Any(char.IsDigit)) {
				return false;
			}
			int countAllowed=word1[0]==word2[0] ? Math.Min(length/LETTERS_PER_DIFFERENCE,DIFFERENCES_MAX) : 1;
			return Math.Abs(word1.Length-word2.Length)<=countAllowed && CountDifferences(word1,word2)<=countAllowed;
		}

		///<summary>How many letters are more, less or other, or swapped with their neighbour.</summary>
		private static int CountDifferences(string word1,string word2) {
			int[,] array=new int[word1.Length+1,word2.Length+1];
			for(int i=0;i<=word1.Length;i++) {
				for(int j=0;j<=word2.Length;j++) {
					if(i==0 || j==0) {
						array[i,j]=i+j;
						continue;
					}
					array[i,j]=Math.Min(Math.Min(array[i-1,j],array[i,j-1])+1,array[i-1,j-1]+(word1[i-1]==word2[j-1] ? 0 : 1));
					if(i>1 && j>1 && word1[i-1]==word2[j-2] && word1[i-2]==word2[j-1]) {
						array[i,j]=Math.Min(array[i,j],array[i-2,j-2]+1);
					}
				}
			}
			return array[word1.Length,word2.Length];
		}
	}
}
