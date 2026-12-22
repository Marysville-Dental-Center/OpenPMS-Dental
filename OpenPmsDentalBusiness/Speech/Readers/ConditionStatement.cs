// The parts of a statement of the exam, as the conditions grammar puts them together (SCRIBE-2; docs/port-notes/SCRIBE-2.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>A tooth, a range or the wisdom teeth, as one member of a list.</summary>
	internal sealed class ToothRef {
		public int Start;
		public int End;
		public List<string> ListTeeth=new List<string>();
		///<summary>Several teeth said as one.</summary>
		public bool IsRange;
		public bool HasPrefix;
		public bool IsLetter;
		///<summary>"And" stands before it.</summary>
		public bool IsJoinedByWord;
		///<summary>Palmer's quadrant, which holds for the numbers after it ("upper right six and seven").</summary>
		public string Quadrant="";
		public ConditionDoubt Doubt;
	}

	///<summary>The teeth of a statement.</summary>
	internal sealed class TeethSaid {
		public int Start;
		public int End;
		public List<ToothRef> ListRefs=new List<ToothRef>();

		public List<string> ListTeeth {
			get {
				return ListRefs.SelectMany(x => x.ListTeeth).ToList();
			}
		}

		public bool HasPrefix {
			get {
				return ListRefs[0].HasPrefix;
			}
		}

		public ConditionDoubt Doubt {
			get {
				return ListRefs.Aggregate(ConditionDoubt.None,(x,y) => x|y.Doubt);
			}
		}
	}

	///<summary>A kind of work with its surfaces.</summary>
	internal sealed class WorkSaid {
		public WorkWord Word=null!;
		public string Surfaces="";
		public int End;
		public bool IsPlural;
		public ConditionDoubt Doubt;
	}

	///<summary>One statement: what is said of some teeth or of an area.</summary>
	internal sealed class ConditionStatement {
		public int Start;
		///<summary>After "and", "there is" and the like.</summary>
		public int StartWords;
		public int End;
		public ConditionKind Kind;
		public TeethSaid? Teeth;
		public List<string> ListAreas=new List<string>();
		public bool IsMouth;
		public List<WorkSaid> ListWorks=new List<WorkSaid>();
		///<summary>Of a finding.</summary>
		public string Surfaces="";
		public bool IsDoneHere;
		///<summary>Tooth and part, for a bridge.</summary>
		public Dictionary<string,BridgeRole>? DictRoles;
		public List<string> ListTeethReplaced=new List<string>();
		public ConditionDoubt Doubt;
		public bool IsPrepFirst;
		///<summary>"Is" or "has" says that what follows is of the teeth before it.</summary>
		public bool HasVerb;
		///<summary>Its teeth come last, so they may belong to what follows.</summary>
		public bool IsTeethLast;

		public bool IsBridge {
			get {
				return DictRoles!=null;
			}
		}

		public bool IsBridgePart {
			get {
				return ListWorks.Exists(x => x.Word.Key==WorkWords.PONTIC || x.Word.Key==WorkWords.RETAINER);
			}
		}

		public ConditionStatement Copy() {
			return (ConditionStatement)MemberwiseClone();
		}

		///<summary>The same for two ways of putting the words together that say the same.</summary>
		public string GetSignature(bool isWithSurfaces=true) {
			string teeth=Teeth==null ? "" : string.Join(",",Teeth.ListTeeth);
			string roles=DictRoles==null ? "" : string.Join(",",DictRoles.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+x.Value));
			return Kind+"|"+teeth+"|"+string.Join(",",ListAreas)+"|"+IsMouth+"|"+string.Join(",",ListWorks.Select(x => x.Word.Key+(isWithSurfaces ? ":"+x.Surfaces : "")))
				+"|"+(isWithSurfaces ? Surfaces : "")+"|"+IsDoneHere
				+"|"+roles+"|"+string.Join(",",ListTeethReplaced);
		}
	}
}
