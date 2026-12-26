// Finds a practice's own procedure code for a spoken kind of work by the code's own words: its description, abbreviation and layman's term (SCRIBE-2b;
// docs/specs/scribe-structured-entry.md, section 4, "The page is filled in beforehand"). For Setup > Chart > Dictation, Words, where a person checks and saves what is found:
// nothing found here is used before that. A pure function over the practice's list. Exactly one code that fits, or none; what is not sure is said with it.
// No procedure code and no text of a code set is here, only single words a dentist or a practice may write.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What was found for one kind of work in one case.</summary>
	public sealed class WorkCodeMatch {
		///<summary>Null when none fits, or several do.</summary>
		public ProcedureCode? ProcedureCode { get; internal set; }
		///<summary>Every code that fits, when there are several.</summary>
		public IReadOnlyList<string> ListSeveral { get; internal set; }=Array.Empty<string>();
		///<summary>What is not sure of the one that fits, as sentences for staff.</summary>
		public IReadOnlyList<string> ListDoubts { get; internal set; }=Array.Empty<string>();
	}

	///<summary>See the head of this file. Made once for a practice's list.</summary>
	public sealed class WorkCodeMatcher {
		#region Words
		///<summary>What practices write for a word, and the word.</summary>
		private static readonly Dictionary<string,string> _dictSame=CreateSame("surface:surf surfs srf surfaces","permanent:perm permanents","primary:prim deciduous baby","anterior:ant ants front","posterior:back",
			"premolar:bicuspid bicuspids bicusp premolars premol bi","molar:molars","upper:maxillary max maxilla","lower:mandibular mand mandible","crown:crn crwn crowns crns",
			"amalgam:amalg amal amalgams alloy","composite:comp compos composites","resin:resins","ceramic:ceram cer ceramics emax disilicate","porcelain:porc","zirconia:zirc zr zirconium",
			"endodontic:endo","canal:canals","buildup:bu buildups","filling:fill fillings filled","sealant:seal sealants","veneer:veneers laminate laminates","implant:implants impl",
			"pontic:pontics pont","retainer:retainers ret","abutment:abutments abut","denture:dentures dent","partial:partials","guard:guards","quadrant:quad quads","apicoectomy:apico apicoectomies",
			"restoration:restorations rest","1:one single","2:two","3:three","4:four","5:five","more:plus","tooth:teeth th","metal:metals metallic","cast:casting","complete:full comp","core:cores");
		///<summary>Another thing than the work itself: its repair, a temporary one, a part of it.</summary>
		private static readonly HashSet<string> _hashSetOther=NewSet("repair repairs recement recementation rebond remove removal temporary temp provisional interim adjust adjustment "
			+"adjustments reline rebase conditioning retreatment retreat maintenance debridement cleaning replace replacement replacing additional add addon consult consultation unspecified missed broken "
			+"cancelled canceled seat seating delivery deliver insert insertion obstruction incomplete inoperable perforation index guide analysis duplicate decoronation connector attachment attachments "
			+"coping overdenture hygiene exam evaluation xray radiograph image cone lengthening gingival graft bar pulpotomy pulpectomy pulpal regeneration immediate precision");
		///<summary>Words that change nothing.</summary>
		private static readonly HashSet<string> _hashSetPlain=NewSet("and or the a an of per for with to on in by at tooth based base type any when required including excluding final restoration "
			+"material surface arch quadrant root therapy treatment filling existing old procedure code dental body placement surgical surgery mouth more unit units fixed removable colored color "
			+"steel pins periodontal all under bridge glass");
		private static readonly string _material="pfm fused porcelain ceramic zirconia gold metal cast noble titanium resin composite acrylic stainless";
		private static readonly Dictionary<string,Rule[]> _dictRules=CreateRules();
		private static readonly HashSet<string> _hashSetKnown=CreateKnown();

		///<summary>One way a text names a kind of work: a word of each group, and none of the others.</summary>
		private sealed class Rule {
			public string[][] ArrayGroups=Array.Empty<string[]>();
			public HashSet<string> HashSetNot=new HashSet<string>(StringComparer.Ordinal);
			///<summary>Said with what this rule finds: it is the next best.</summary>
			public string Doubt="";
		}

		private static HashSet<string> NewSet(string words) {
			return new HashSet<string>(words.Split(' '),StringComparer.Ordinal);
		}

		private static Dictionary<string,string> CreateSame(params string[] arraySame) {
			Dictionary<string,string> dictSame=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string same in arraySame) {
				string[] arrayParts=same.Split(':');
				foreach(string word in arrayParts[1].Split(' ')) {
					if(!dictSame.ContainsKey(word)) {
						dictSame[word]=arrayParts[0];
					}
				}
			}
			return dictSame;
		}

		///<summary>needs: groups separated by "+", words of a group by a space.</summary>
		private static Rule Create(string needs,string not="",string doubt="") {
			return new Rule { ArrayGroups=needs.Split('+').Select(x => x.Split(' ')).ToArray(),HashSetNot=NewSet(not),Doubt=doubt };
		}

		private static Dictionary<string,Rule[]> CreateRules() {
			const string notCrown="crown inlay onlay veneer pontic retainer bridge denture implant abutment buildup core sealant guard";
			const string notFilling="amalgam composite resin silver white ionomer glass gold porcelain ceramic";
			const string notOfBridge="pontic retainer bridge denture inlay onlay veneer";
			const string notOfImplant="implant abutment supported";
			const string notTooth="buildup core post partial";
			Dictionary<string,Rule[]> dictRules=new Dictionary<string,Rule[]>(StringComparer.Ordinal) {
				{ "Amalgam",new[] { Create("amalgam silver",notCrown) } },
				{ "Composite",new[] { Create("composite resin white colored","ionomer glass amalgam infiltration preventive "+notCrown) } },
				{ "GlassIonomer",new[] { Create("ionomer","amalgam "+notCrown) } },
				{ "Filling",new[] { Create("filling restoration",notFilling+" canal endodontic excluding "+notCrown) } },
				{ "Inlay",new[] { Create("inlay","onlay crown pontic retainer bridge") } },
				{ "Onlay",new[] { Create("onlay","crown pontic retainer bridge") } },
				{ "Sealant",new[] { Create("sealant","composite") } },
				{ "Veneer",new[] { Create("veneer","crown denture pontic retainer") } },
				{ "Crown",new[] { Create("crown",_material+" ssc fgc "+notOfBridge+" "+notOfImplant+" "+notTooth) } },
				{ "CrownPfm",new[] { Create("pfm",notOfBridge+" "+notOfImplant+" "+notTooth),Create("crown+porcelain+fused",notOfBridge+" "+notOfImplant+" "+notTooth) } },
				{ "CrownZirconia",new[] { Create("crown+zirconia","fused pfm "+notOfBridge+" "+notOfImplant+" "+notTooth),
					Create("crown+ceramic porcelain","fused pfm metal noble resin zirconia "+notOfBridge+" "+notOfImplant+" "+notTooth,"The description says ceramic or porcelain, not zirconia.") } },
				{ "CrownCeramic",new[] { Create("crown+ceramic porcelain","fused pfm metal noble resin zirconia "+notOfBridge+" "+notOfImplant+" "+notTooth) } },
				{ "CrownGold",new[] { Create("fgc"),Create("crown+gold metal cast","porcelain fused pfm ceramic resin zirconia stainless "+notOfBridge+" "+notOfImplant+" "+notTooth) } },
				{ "CrownStainless",new[] { Create("ssc"),Create("crown+stainless",notOfBridge+" "+notOfImplant+" window") } },
				{ "RootCanal",new[] { Create("rct","apicoectomy"),Create("canal","apicoectomy post obturation"),Create("endodontic+therapy","apicoectomy") } },
				{ "Apicoectomy",new[] { Create("apicoectomy") } },
				{ "PostCore",new[] { Create("post+core","implant") } },
				{ "Post",new[] { Create("post","core buildup crown implant surface filling composite resin amalgam op") } },
				{ "Buildup",new[] { Create("buildup","post implant"),Create("build+up","post implant") } },
				{ "Implant",new[] { Create("implant","crown abutment supported denture pontic retainer prosthesis partial custom prefabricated screw") } },
				{ "ImplantCrown",new[] { Create("crown+implant","pontic retainer denture bridge"),Create("crown+abutment+supported","pontic retainer denture bridge") } },
				{ "Denture",new[] { Create("denture","partial tooth implant abutment supported") } },
				{ "PartialDenture",new[] { Create("partial","crown crowns implant fixed veneer") } },
				{ "NightGuard",new[] { Create("nightguard"),Create("night occlusal bite+guard","athletic sports") } },
				{ "BondedRetainer",new[] { Create("retainer+bonded fixed lingual","crown pontic bridge implant abutment "+_material) } },
				{ "ScalingRootPlaning",new[] { Create("srp"),Create("scaling+planing") } },
			};
			foreach(WorkWord workWord in WorkWords.ListWords.Where(x => x.BridgeRole!=BridgeRole.None && !x.IsCodeAsked)) {
				string part=workWord.BridgeRole==BridgeRole.Pontic ? "pontic" : "retainer abutment";
				string not="inlay onlay implant supported bonded lingual"+(workWord.BridgeRole==BridgeRole.Pontic ? "" : " pontic");
				switch(workWord.Material) {
					case BridgeMaterial.Pfm:
						dictRules[workWord.Key]=new[] { Create(part+"+pfm",not),Create(part+"+porcelain+fused",not) };
						break;
					case BridgeMaterial.Ceramic:
						dictRules[workWord.Key]=new[] { Create(part+"+ceramic porcelain zirconia","fused pfm metal noble resin "+not) };
						break;
					default:
						dictRules[workWord.Key]=new[] { Create(part+"+gold metal cast","porcelain fused pfm ceramic resin zirconia "+not) };
						break;
				}
			}
			return dictRules;
		}

		private static HashSet<string> CreateKnown() {
			HashSet<string> hashSetKnown=NewSet("1 2 3 4 5 anterior posterior post premolar molar primary permanent upper lower complete");
			hashSetKnown.UnionWith(_hashSetPlain);
			hashSetKnown.UnionWith(_dictRules.Values.SelectMany(x => x).SelectMany(x => x.ArrayGroups).SelectMany(x => x));
			return hashSetKnown;
		}
		#endregion Words

		///<summary>One of a code's texts, as words, with what it says of the case.</summary>
		private sealed class CodeText {
			public List<string> ListWords=new List<string>();
			///<summary>Empty when it says nothing of it.</summary>
			public HashSet<int> HashSetCounts=new HashSet<int>();
			public HashSet<WorkPosition> HashSetPositions=new HashSet<WorkPosition>();
			public HashSet<WorkDentition> HashSetDentitions=new HashSet<WorkDentition>();
			public HashSet<string> HashSetArches=new HashSet<string>(StringComparer.Ordinal);
		}

		private readonly List<(ProcedureCode Code,List<CodeText> ListTexts)> _listCodes;

		public WorkCodeMatcher(PracticeCodes practiceCodes) {
			_listCodes=practiceCodes.ListProcedureCodes.Where(x => practiceCodes.CanEnter(x.CodeNum))
				.Select(x => (x,new[] { x.Descript,x.AbbrDesc,x.LaymanTerm }.Where(y => !string.IsNullOrWhiteSpace(y)).Select(y => Read(y!)).ToList())).ToList();
		}

		#region Reading a text
		///<summary>"2SurfPost" and "Resin, two surfaces (posterior)" as words, in the words used here.</summary>
		internal static List<string> GetWords(string text) {
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<text.Length;i++) {
				char c=text[i];
				if(c=='+') {
					stringBuilder.Append(" more ");
					continue;
				}
				if(!char.IsLetterOrDigit(c)) {
					stringBuilder.Append(' ');
					continue;
				}
				bool isNewWord=i>0 && char.IsLetterOrDigit(text[i-1]) && (char.IsDigit(c)!=char.IsDigit(text[i-1])
					|| (char.IsUpper(c) && (char.IsLower(text[i-1]) || (i+1<text.Length && char.IsLower(text[i+1])))));//"2SurfPost", "PFMCrn"
				stringBuilder.Append(isNewWord ? " " : "").Append(char.ToLowerInvariant(c));
			}
			return stringBuilder.ToString().Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => _dictSame.TryGetValue(x,out string? same) ? same : x).ToList();
		}

		private static CodeText Read(string text) {
			CodeText codeText=new CodeText { ListWords=GetWords(text) };
			List<string> listWords=codeText.ListWords;
			for(int i=0;i<listWords.Count;i++) {
				switch(listWords[i]) {
					case "surface":
						ReadCount(codeText,i);
						break;
					case "s":
						if(i>0 && GetCount(listWords[i-1])>0) {
							ReadCount(codeText,i);//"2s"
						}
						break;
					case "anterior":
						codeText.HashSetPositions.Add(WorkPosition.Anterior);
						break;
					case "posterior":
						codeText.HashSetPositions.Add(WorkPosition.Posterior);
						break;
					case "premolar":
						codeText.HashSetPositions.Add(WorkPosition.Premolar);
						break;
					case "molar":
						codeText.HashSetPositions.Add(WorkPosition.Molar);
						break;
					case "primary":
						codeText.HashSetDentitions.Add(WorkDentition.Primary);
						break;
					case "permanent":
						codeText.HashSetDentitions.Add(WorkDentition.Permanent);
						break;
					case "upper":
						codeText.HashSetArches.Add("U");
						break;
					case "lower":
						codeText.HashSetArches.Add("L");
						break;
				}
			}
			return codeText;
		}

		private static int GetCount(string word) {
			return word.Length==1 && word[0]>='1' && word[0]<='5' ? word[0]-'0' : 0;
		}

		///<summary>"Two surfaces", "four or more surfaces", "1-2 surfaces", before the word at this place.</summary>
		private static void ReadCount(CodeText codeText,int index) {
			List<string> listWords=codeText.ListWords;
			int before=index-1;
			bool isOrMore=before>=0 && listWords[before]=="more";
			if(isOrMore) {
				before--;
				if(before>=0 && listWords[before]=="or") {
					before--;
				}
			}
			int countLast=before>=0 ? GetCount(listWords[before]) : 0;
			if(countLast==0) {
				return;
			}
			int countFirst=before>0 && GetCount(listWords[before-1])>0 ? GetCount(listWords[before-1]) : countLast;
			for(int i=Math.Min(countFirst,countLast);i<=(isOrMore ? 5 : countLast);i++) {
				codeText.HashSetCounts.Add(i);
			}
		}
		#endregion Reading a text

		///<summary>The one code of the practice's list that fits this kind of work in this case. conditions: the case; its code is not looked at.</summary>
		public WorkCodeMatch Match(WorkWord workWord,WorkCodeChoice conditions) {
			if(!_dictRules.TryGetValue(workWord.Key,out Rule[]? arrayRules)) {
				return new WorkCodeMatch();
			}
			List<(ProcedureCode Code,List<string> ListDoubts,bool IsNextBest)> listFits=new List<(ProcedureCode,List<string>,bool)>();
			foreach((ProcedureCode procedureCode,List<CodeText> listTexts) in _listCodes) {
				Rule? rule=Array.Find(arrayRules,x => IsNamed(x,listTexts,workWord));
				if(rule==null || listTexts.Exists(x => IsOther(x) || !IsCase(x,workWord,conditions))) {
					continue;
				}
				string areaDoubt=GetAreaDoubt(procedureCode,workWord,conditions,out bool isAreaFit);
				if(!isAreaFit) {
					continue;
				}
				List<string> listDoubts=new List<string> { rule.Doubt,areaDoubt };
				listDoubts.AddRange(GetDoubts(procedureCode,workWord,listTexts));
				listFits.Add((procedureCode,listDoubts.FindAll(x => x!=""),rule.Doubt!=""));
			}
			if(listFits.Exists(x => !x.IsNextBest)) {
				listFits.RemoveAll(x => x.IsNextBest);
			}
			if(listFits.Count!=1) {
				return new WorkCodeMatch { ListSeveral=listFits.ConvertAll(x => x.Code.ProcCode) };
			}
			return new WorkCodeMatch { ProcedureCode=listFits[0].Code,ListDoubts=listFits[0].ListDoubts };
		}

		///<summary>One text of the code has a word of each group, and none of its texts says another thing.</summary>
		private static bool IsNamed(Rule rule,List<CodeText> listTexts,WorkWord workWord) {
			return listTexts.Exists(x => rule.ArrayGroups.All(y => y.Any(z => x.ListWords.Contains(z))))
				&& !listTexts.Exists(x => x.ListWords.Exists(y => rule.HashSetNot.Contains(y) && !(y=="post" && workWord.Area==WorkArea.Surfaces)));
		}

		private static bool IsOther(CodeText codeText) {
			List<string> listWords=codeText.ListWords;
			return listWords.Exists(x => _hashSetOther.Contains(x))
				|| Enumerable.Range(0,Math.Max(0,listWords.Count-1)).Any(x => listWords[x]=="3" && listWords[x+1]=="4" && codeText.HashSetCounts.Count==0);//a 3/4 crown
		}

		///<summary>False when the text says another case: another number of surfaces, other teeth.</summary>
		private static bool IsCase(CodeText codeText,WorkWord workWord,WorkCodeChoice conditions) {
			if(conditions.SurfaceCount>0 && codeText.HashSetCounts.Count>0 && !codeText.HashSetCounts.Contains(conditions.SurfaceCount)) {
				return false;
			}
			if(conditions.Arch!="" && codeText.HashSetArches.Count>0 && !codeText.HashSetArches.Contains(conditions.Arch)) {
				return false;
			}
			if(codeText.HashSetDentitions.Count>0 && !(conditions.Dentition==WorkDentition.Any ? codeText.HashSetDentitions.Contains(WorkDentition.Permanent)
				: codeText.HashSetDentitions.Contains(conditions.Dentition)))
			{
				return false;
			}
			HashSet<WorkPosition> hashSetPositions=new HashSet<WorkPosition>(codeText.HashSetPositions);
			if(workWord.Area==WorkArea.Surfaces && codeText.ListWords.Contains("post")) {
				hashSetPositions.Add(WorkPosition.Posterior);//"2 surf post"
			}
			if(hashSetPositions.Contains(WorkPosition.Premolar) && hashSetPositions.Contains(WorkPosition.Molar)) {
				hashSetPositions.Add(WorkPosition.Posterior);
			}
			if(hashSetPositions.Count==0) {
				return true;
			}
			switch(conditions.Position) {
				case WorkPosition.Any:
					return hashSetPositions.Contains(WorkPosition.Anterior) && hashSetPositions.Contains(WorkPosition.Posterior);
				case WorkPosition.Premolar:
				case WorkPosition.Molar:
					return hashSetPositions.Contains(conditions.Position) || (codeText.HashSetPositions.Contains(WorkPosition.Posterior));
				default:
					return hashSetPositions.Contains(conditions.Position);
			}
		}

		private static string GetAreaDoubt(ProcedureCode procedureCode,WorkWord workWord,WorkCodeChoice conditions,out bool isAreaFit) {
			isAreaFit=true;
			switch(workWord.Area) {
				case WorkArea.Surfaces:
					isAreaFit=procedureCode.TreatArea==TreatmentArea.Surf;
					return "";
				case WorkArea.Tooth:
					isAreaFit=procedureCode.TreatArea==TreatmentArea.Tooth;
					return "";
				case WorkArea.Quadrant:
					isAreaFit=procedureCode.TreatArea==TreatmentArea.Quad;
					return "";
				case WorkArea.Arch:
					isAreaFit=procedureCode.TreatArea==TreatmentArea.Arch || procedureCode.TreatArea==TreatmentArea.ToothRange;
					return procedureCode.TreatArea==TreatmentArea.ToothRange ? "It asks for the teeth it replaces, which must be said too." : "";
				default:
					isAreaFit=procedureCode.TreatArea==TreatmentArea.Mouth || procedureCode.TreatArea==TreatmentArea.None || procedureCode.TreatArea==TreatmentArea.Arch;
					return procedureCode.TreatArea==TreatmentArea.Arch ? "It asks for the arch, which must be said too." : "";
			}
		}

		private static List<string> GetDoubts(ProcedureCode procedureCode,WorkWord workWord,List<CodeText> listTexts) {
			List<string> listDoubts=new List<string>();
			if((workWord.CodeFacts&WorkCodeFacts.SurfaceCount)!=0 && listTexts.TrueForAll(x => x.HashSetCounts.Count==0)) {
				listDoubts.Add("The description does not say how many surfaces.");
			}
			if((workWord.CodeFacts&WorkCodeFacts.ToothType)!=0 && listTexts.TrueForAll(x => x.HashSetPositions.Count==0)) {
				listDoubts.Add("The description does not say which teeth.");
			}
			if((workWord.CodeFacts&WorkCodeFacts.Arch)!=0 && listTexts.TrueForAll(x => x.HashSetArches.Count==0)) {
				listDoubts.Add("The description does not say upper or lower.");
			}
			ToothPaintingType[] arrayPainted=GetPainted(workWord);
			if(arrayPainted.Length>0 && procedureCode.PaintType!=ToothPaintingType.None && !arrayPainted.Contains(procedureCode.PaintType)) {
				listDoubts.Add("The tooth chart draws this code as "+GetPaintName(procedureCode.PaintType)+".");
			}
			if(procedureCode.IsProsth && (workWord.Area==WorkArea.Surfaces || workWord.Area==WorkArea.Quadrant || workWord.Key=="Sealant" || workWord.Key=="RootCanal" || workWord.Key=="Apicoectomy")
				&& workWord.Key!="Inlay" && workWord.Key!="Onlay")
			{
				listDoubts.Add("This code is marked as a prosthesis.");
			}
			List<string> listUnknown=GetWords(procedureCode.Descript??"").FindAll(x => !_hashSetKnown.Contains(x)).Distinct().Take(5).ToList();
			if(listUnknown.Count>0) {
				listDoubts.Add("The description also says \""+string.Join(" ",listUnknown)+"\".");
			}
			return listDoubts;
		}

		///<summary>How the tooth chart may draw a kind of work; empty for one it has no picture of.</summary>
		internal static ToothPaintingType[] GetPainted(WorkWord workWord) {
			if(workWord.BridgeRole==BridgeRole.Pontic) {
				return new[] { ToothPaintingType.BridgeDark,ToothPaintingType.BridgeLight };
			}
			if(workWord.BridgeRole==BridgeRole.Abutment) {
				return new[] { ToothPaintingType.BridgeDark,ToothPaintingType.BridgeLight,ToothPaintingType.CrownDark,ToothPaintingType.CrownLight };
			}
			switch(workWord.Key) {
				case "Amalgam":
					return new[] { ToothPaintingType.FillingDark };
				case "Composite":
				case "GlassIonomer":
					return new[] { ToothPaintingType.FillingLight };
				case "Filling":
					return new[] { ToothPaintingType.FillingDark,ToothPaintingType.FillingLight };
				case "Inlay":
				case "Onlay":
					return new[] { ToothPaintingType.FillingDark,ToothPaintingType.FillingLight,ToothPaintingType.CrownDark,ToothPaintingType.CrownLight };
				case "Sealant":
					return new[] { ToothPaintingType.Sealant };
				case "Veneer":
					return new[] { ToothPaintingType.Veneer };
				case "Crown":
				case "CrownPfm":
				case "ImplantCrown":
					return new[] { ToothPaintingType.CrownDark,ToothPaintingType.CrownLight };
				case "CrownZirconia":
				case "CrownCeramic":
					return new[] { ToothPaintingType.CrownLight };
				case "CrownGold":
				case "CrownStainless":
					return new[] { ToothPaintingType.CrownDark };
				case "RootCanal":
				case "Apicoectomy":
					return new[] { ToothPaintingType.RCT };
				case "PostCore":
				case "Post":
				case "Buildup":
					return new[] { ToothPaintingType.PostBU };
				case "Implant":
					return new[] { ToothPaintingType.Implant };
				case "Denture":
				case "PartialDenture":
					return new[] { ToothPaintingType.DentureDark,ToothPaintingType.DentureLight };
				default:
					return Array.Empty<ToothPaintingType>();
			}
		}

		private static string GetPaintName(ToothPaintingType toothPaintingType) {
			switch(toothPaintingType) {
				case ToothPaintingType.RCT:
					return "a root canal";
				case ToothPaintingType.PostBU:
					return "a post or buildup";
				case ToothPaintingType.FillingDark:
					return "a dark filling";
				case ToothPaintingType.FillingLight:
					return "a light filling";
				case ToothPaintingType.CrownDark:
					return "a dark crown";
				case ToothPaintingType.CrownLight:
					return "a light crown";
				case ToothPaintingType.BridgeDark:
					return "a dark pontic";
				case ToothPaintingType.BridgeLight:
					return "a light pontic";
				case ToothPaintingType.DentureDark:
				case ToothPaintingType.DentureLight:
					return "a denture";
				case ToothPaintingType.RetainedRoot:
					return "a retained root";
				case ToothPaintingType.SpaceMaintainer:
					return "a space maintainer";
				case ToothPaintingType.Text:
				case ToothPaintingType.TextBelow:
					return "a text";
				case ToothPaintingType.Implant:
					return "an implant";
				case ToothPaintingType.Extraction:
					return "an extraction";
				default:
					return "a "+toothPaintingType.ToString().ToLowerInvariant();
			}
		}
	}
}
