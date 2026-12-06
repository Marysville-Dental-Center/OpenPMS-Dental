// The benchmark's synthetic dental dictation (SCRIBE-0, docs/specs/scribing.md section 8.1): sentences written for this benchmark, with tooth
// numbers, surfaces, quadrants, millimetre values, mobility and furcation grades and common clinical abbreviations. No CDT code and no CDT
// descriptor text (the project's copyright rule); no patient, no person. Dental terms are in braces. The spoken form, which the speech synthesiser
// reads, spells the abbreviations letter by letter as a clinician says them; the written form, without the braces, is the reference.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text;

namespace ScribeBench {
	public static class Corpus {
		///<summary>The clip transcribed first in each process and not counted (the Vulkan build compiles its shaders on the first transcription).</summary>
		public const string WarmUp="This is the warm up sentence of the dictation benchmark, which is not scored.";

		///<summary>The prompt of the runs with a prompt, written for the purpose (not built from the sentences below): the kinds of words a dental
		///note uses. No CDT text.</summary>
		public const string DentalPrompt="Dental chart note. Teeth are numbered 1 to 32. Surfaces: mesial, distal, occlusal, buccal, lingual, facial, incisal. "
			+"Quadrants: upper right, upper left, lower left, lower right. Probing depths and recession in mm. Abbreviations: MOD, MO, DO, MODB, OB, PFM, "
			+"RCT, SRP, BWX, FMX, PA, CEJ.";

		public static readonly string[] Sentences={
			"Tooth {3} {MOD} composite, no complications.",
			"Tooth {14} has a {DO} amalgam with recurrent decay.",
			"Placed a {PFM} crown on tooth {19}.",
			"Completed {RCT} on tooth {30}, four canals.",
			"Took {BWX} and a {PA} of tooth {12}.",
			"{FMX} taken today, no new findings.",
			"{SRP} {upper right} and {lower right} quadrants.",
			"Probing depths on tooth {2} are {5} {4} {6} on the {buccal}.",
			"Tooth {18} {mesial} pocket of {7} {mm} with bleeding.",
			"{Lingual} recession of {2} {mm} on tooth {24}.",
			"Tooth {31} {occlusal} sealant placed.",
			"Grade {2} mobility on tooth {25}.",
			"Class {2} furcation on tooth {3} {buccal}.",
			"{Upper left} quadrant, tooth {13} {MO} composite.",
			"Patient reports sensitivity on tooth {21} {facial}.",
			"Extracted tooth {32}, sutures placed.",
			"Tooth {9} {incisal} edge fracture, bonded with composite.",
			"Recommend a crown on tooth {15} due to a large {MODB} restoration.",
			"Tooth {4} {distal} caries, {DO} composite planned.",
			"{Lower left} quadrant anesthetized, tooth {20} {OB} composite.",
			"Periapical radiolucency at tooth {29}, refer for {RCT}.",
			"Gingival margin {1} {mm} below the {CEJ} on tooth {6}.",
			"Tooth {11} {facial} veneer cemented.",
			"Bleeding on probing at teeth {26} and {27}.",
			"Tooth {17} impacted, refer for extraction.",
			"Probing depths {3} {2} {3} on the {lingual} of tooth {30}.",
			"Tooth {7} {mesial} {incisal} composite.",
			"{BWX} show interproximal decay on tooth {5} {distal}.",
			"{Occlusal} guard delivered for the upper arch.",
			"Tooth {22} {lingual} rest seat prepared.",
			"Implant at tooth {19}, healing abutment placed.",
			"Tooth {12} {DO} composite, contact checked with floss.",
			"Pocket depth {8} {mm} on tooth {15} {distal}.",
			"Furcation involvement grade {1} on tooth {14}.",
			"{SRP} {upper left} quadrant with local anesthesia.",
			"Recession of {3} {mm} on tooth {23} {facial}.",
			"Tooth {28} {occlusal} {buccal} composite, shade matched.",
			"Tooth {10} root canal treatment started, access opened.",
			"Crown preparation on tooth {30}, temporary placed.",
			"Mobility grade {1} on teeth {24} and {25}.",
			"Tooth {16} partially erupted, monitor.",
			"Fluoride varnish applied to teeth {2} to {15}.",
			"Tooth {13} {MOD} onlay seated.",
			"The {PA} of tooth {29} shows a widened ligament space.",
			"Tooth {2} {MO} amalgam replaced with composite.",
			"Probing {4} {4} {5} on the {buccal} of tooth {18}.",
			"{Lower right} quadrant, tooth {31} {DO} composite.",
			"Tooth {27} {facial} abfraction lesion restored.",
			"Tooth {1} extracted, socket preserved.",
			"Tooth {20} {occlusal} pit, sealant placed.",
			"{CEJ} to gingival margin {2} {mm} on tooth {11}.",
			"Tooth {6} {lingual} composite, rubber dam used.",
			"Periodontal maintenance, generalized pockets of {4} {mm}.",
			"Tooth {19} {MOD} crown recommended.",
			"Tooth {3} {buccal} pit composite.",
			"Tooth {26} {incisal} wear noted.",
			"Tooth {21} {distal} caries seen on the {BWX}.",
			"Tooth {8} {facial} recession of {1.5} {mm}.",
			"Tooth {32} {distal} pocket of {6} {mm}.",
			"Tooth {5} {MO} composite, occlusion adjusted.",
		};

		///<summary>The written reference: the sentence without its braces.</summary>
		public static string GetWritten(string sentence) {
			return sentence.Replace("{","").Replace("}","");
		}

		///<summary>What the synthesiser reads: the written form, with each word of two to four capital letters spelt ("M. O. D.").</summary>
		public static string GetSpoken(string sentence) {
			string written=GetWritten(sentence);
			StringBuilder stringBuilder=new StringBuilder();
			foreach(string word in written.Split(' ')) {
				if(stringBuilder.Length>0) {
					stringBuilder.Append(' ');
				}
				string core=word.TrimEnd(',','.');
				string tail=word.Substring(core.Length);
				if(core.Length>=2 && core.Length<=4 && IsAllCapitals(core)) {
					List<string> listLetters=new List<string>();
					foreach(char c in core) {
						listLetters.Add(c+".");
					}
					stringBuilder.Append(string.Join(" ",listLetters));
					stringBuilder.Append(tail.Replace(".",""));
					if(tail.Contains(".")) {
						stringBuilder.Append('.');
					}
					continue;
				}
				stringBuilder.Append(word);
			}
			return stringBuilder.ToString();
		}

		private static bool IsAllCapitals(string word) {
			foreach(char c in word) {
				if(c<'A' || c>'Z') {
					return false;
				}
			}
			return true;
		}
	}
}
