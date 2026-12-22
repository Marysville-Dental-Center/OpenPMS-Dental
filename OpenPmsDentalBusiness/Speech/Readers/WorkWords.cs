// The words a dentist uses for kinds of existing work, kept apart from procedure codes (SCRIBE-2; docs/specs/scribe-structured-entry.md, section 4). A kind of work
// has a key that never changes (the practice's choices are saved under it), a name shown to staff, and the ways it is said. No procedure code and no text of a code
// set is here: which code a kind of work gets is the practice's own (ConditionCodes).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>What a kind of work is on.</summary>
	public enum WorkArea {
		///<summary>A whole tooth: a crown, a root canal.</summary>
		Tooth,
		///<summary>Surfaces of a tooth: a filling, an onlay.</summary>
		Surfaces,
		///<summary>The upper or the lower arch: a denture.</summary>
		Arch,
		///<summary>The mouth, or one arch when it is said: a night guard.</summary>
		Mouth,
		///<summary>A quadrant.</summary>
		Quadrant,
		///<summary>Several teeth, each with its part: a bridge.</summary>
		Bridge,
	}

	///<summary>What a kind of work's code depends on, besides the kind itself.</summary>
	[Flags]
	public enum WorkCodeFacts {
		None=0,
		///<summary>The number of surfaces.</summary>
		SurfaceCount=1,
		///<summary>Anterior or posterior.</summary>
		Position=2,
		///<summary>Anterior, premolar or molar.</summary>
		ToothType=4,
		///<summary>Upper or lower.</summary>
		Arch=8,
		///<summary>A primary or a permanent tooth.</summary>
		Dentition=16,
	}

	///<summary>One kind of work. Immutable.</summary>
	public sealed class WorkWord {
		///<summary>Letters only; saved with the practice's choices, so it never changes.</summary>
		public string Key { get; }
		///<summary>As staff read it.</summary>
		public string Name { get; }
		public WorkArea Area { get; }
		public WorkCodeFacts CodeFacts { get; }
		///<summary>It stands where a tooth is missing: an implant, a pontic.</summary>
		public bool IsForMissingTooth { get; }
		///<summary>The ways it is said, in lower case, one space between words. A plural of the last word is understood too.</summary>
		public IReadOnlyList<string> Spoken { get; }

		internal WorkWord(string key,string name,WorkArea area,WorkCodeFacts codeFacts,bool isForMissingTooth,params string[] arraySpoken) {
			Key=key;
			Name=name;
			Area=area;
			CodeFacts=codeFacts;
			IsForMissingTooth=isForMissingTooth;
			Spoken=arraySpoken;
		}
	}

	///<summary>One kind of work found among the words.</summary>
	public readonly struct WorkMatch {
		public WorkWord Word { get; }
		public int CountTokens { get; }
		public bool IsPlural { get; }

		internal WorkMatch(WorkWord word,int countTokens,bool isPlural) {
			Word=word;
			CountTokens=countTokens;
			IsPlural=isPlural;
		}
	}

	///<summary>See the head of this file.</summary>
	public static class WorkWords {
		public const string BRIDGE="Bridge";
		public const string PONTIC="Pontic";
		public const string RETAINER="BridgeRetainer";
		public const string DENTURE="Denture";
		public const string PARTIAL="PartialDenture";
		private const WorkCodeFacts FILLING=WorkCodeFacts.SurfaceCount|WorkCodeFacts.Position|WorkCodeFacts.Dentition;

		///<summary>Every kind, in the order staff see them. Fixed data.</summary>
		public static readonly IReadOnlyList<WorkWord> ListWords=new[] {
			new WorkWord("Amalgam","Amalgam",WorkArea.Surfaces,FILLING,false,"amalgam","amalgam filling","amalgam restoration","silver filling"),
			new WorkWord("Composite","Composite",WorkArea.Surfaces,FILLING,false,"composite","composite filling","composite resin","composite restoration","resin composite","resin",
				"resin filling","white filling","tooth colored filling"),
			new WorkWord("GlassIonomer","Glass ionomer",WorkArea.Surfaces,FILLING,false,"glass ionomer","glass ionomer filling"),
			new WorkWord("Filling","Filling (material not said)",WorkArea.Surfaces,FILLING,false,"filling","restoration"),
			new WorkWord("Inlay","Inlay",WorkArea.Surfaces,WorkCodeFacts.SurfaceCount,false,"inlay"),
			new WorkWord("Onlay","Onlay",WorkArea.Surfaces,WorkCodeFacts.SurfaceCount,false,"onlay"),
			new WorkWord("Sealant","Sealant",WorkArea.Tooth,WorkCodeFacts.None,false,"sealant"),
			new WorkWord("Veneer","Veneer",WorkArea.Tooth,WorkCodeFacts.None,false,"veneer"),
			new WorkWord("Crown","Crown (material not said)",WorkArea.Tooth,WorkCodeFacts.None,false,"crown","full crown","full coverage crown"),
			new WorkWord("CrownPfm","PFM crown",WorkArea.Tooth,WorkCodeFacts.None,false,"pfm","pfm crown","p f m","p f m crown","crown pfm","porcelain fused to metal",
				"porcelain fused to metal crown"),
			new WorkWord("CrownZirconia","Zirconia crown",WorkArea.Tooth,WorkCodeFacts.None,false,"zirconia","zirconia crown","crown zirconia"),
			new WorkWord("CrownCeramic","Ceramic crown",WorkArea.Tooth,WorkCodeFacts.None,false,"ceramic crown","crown ceramic","all ceramic crown","porcelain crown","emax",
				"emax crown","e max","e max crown"),
			new WorkWord("CrownGold","Gold crown",WorkArea.Tooth,WorkCodeFacts.None,false,"gold crown","crown gold","full gold crown","full cast crown","fgc"),
			new WorkWord("CrownStainless","Stainless steel crown",WorkArea.Tooth,WorkCodeFacts.Dentition,false,"stainless steel crown","crown stainless steel","ssc","s s c"),
			new WorkWord("RootCanal","Root canal",WorkArea.Tooth,WorkCodeFacts.ToothType,false,"root canal","root canal treatment","root canal therapy","rct","r c t"),
			new WorkWord("Apicoectomy","Apicoectomy",WorkArea.Tooth,WorkCodeFacts.ToothType,false,"apicoectomy","apico"),
			new WorkWord("PostCore","Post and core",WorkArea.Tooth,WorkCodeFacts.None,false,"post and core","post core"),
			new WorkWord("Post","Post",WorkArea.Tooth,WorkCodeFacts.None,false,"post"),
			new WorkWord("Buildup","Core buildup",WorkArea.Tooth,WorkCodeFacts.None,false,"buildup","build up","core buildup","core build up"),
			new WorkWord("Implant","Implant",WorkArea.Tooth,WorkCodeFacts.None,true,"implant","dental implant"),
			new WorkWord("ImplantCrown","Implant crown",WorkArea.Tooth,WorkCodeFacts.None,true,"implant crown","implant supported crown"),
			new WorkWord(BRIDGE,"Bridge",WorkArea.Bridge,WorkCodeFacts.None,false,"bridge","fixed bridge"),
			new WorkWord(PONTIC,"Pontic",WorkArea.Tooth,WorkCodeFacts.None,true,"pontic"),
			new WorkWord(RETAINER,"Bridge retainer",WorkArea.Tooth,WorkCodeFacts.None,false,"bridge abutment","bridge retainer","retainer crown","abutment crown"),
			new WorkWord(DENTURE,"Denture",WorkArea.Arch,WorkCodeFacts.Arch,false,"denture","full denture","complete denture"),
			new WorkWord(PARTIAL,"Partial denture",WorkArea.Arch,WorkCodeFacts.Arch,false,"partial","partial denture","removable partial","removable partial denture"),
			new WorkWord("NightGuard","Night guard",WorkArea.Mouth,WorkCodeFacts.None,false,"night guard","nightguard","occlusal guard"),
			new WorkWord("BondedRetainer","Bonded retainer",WorkArea.Arch,WorkCodeFacts.Arch,false,"bonded retainer","fixed retainer","lingual retainer"),
			new WorkWord("ScalingRootPlaning","Scaling and root planing",WorkArea.Quadrant,WorkCodeFacts.None,false,"scaling and root planing","srp","s r p"),
		};

		private static readonly HashSet<string> _hashSetWords=new HashSet<string>(ListWords.SelectMany(x => x.Spoken).SelectMany(x => x.Split(' '))
			.SelectMany(x => new[] { x,x+"s" }),StringComparer.Ordinal);

		///<summary>The kind of that key, or null.</summary>
		public static WorkWord? Find(string? key) {
			return ListWords.FirstOrDefault(x => string.Equals(x.Key,key,StringComparison.Ordinal));
		}

		///<summary>True for a word that stands in the name of a kind of work, so a phrase cut inside the name is waited for.</summary>
		public static bool IsPartOfOne(string word) {
			return _hashSetWords.Contains(word);
		}

		///<summary>The kind that begins at this place, by the longest of its names that stands there: "implant crown" is never an implant and then a crown. More than one only
		///when two kinds have the same name.</summary>
		public static List<WorkMatch> Match(Func<int,string?> funcGetWord,int index) {
			List<WorkMatch> listWorkMatches=new List<WorkMatch>();
			foreach(WorkWord workWord in ListWords) {
				foreach(string spoken in workWord.Spoken) {
					string[] arrayWords=spoken.Split(' ');
					bool isPlural=false;
					bool isMatch=true;
					for(int i=0;i<arrayWords.Length && isMatch;i++) {
						string? word=funcGetWord(index+i);
						if(word==arrayWords[i]) {
							continue;
						}
						isPlural=i==arrayWords.Length-1 && word==arrayWords[i]+"s";
						isMatch=isPlural;
					}
					if(isMatch) {
						listWorkMatches.Add(new WorkMatch(workWord,arrayWords.Length,isPlural));
					}
				}
			}
			return listWorkMatches.FindAll(x => x.CountTokens==listWorkMatches.Max(y => y.CountTokens));
		}

		///<summary>The kind whose name is exactly this text (punctuation and case do not matter), or null: for the names a practice gives its AutoCodes and buttons.
		///</summary>
		public static WorkWord? FindByName(string? name) {
			List<SpokenToken> listTokens=SpokenDental.Tokenize(name);
			List<WorkMatch> listWorkMatches=Match(x => x<listTokens.Count ? listTokens[x].Text : null,0).FindAll(x => x.CountTokens==listTokens.Count);
			return listWorkMatches.Count==1 ? listWorkMatches[0].Word : null;
		}
	}
}
