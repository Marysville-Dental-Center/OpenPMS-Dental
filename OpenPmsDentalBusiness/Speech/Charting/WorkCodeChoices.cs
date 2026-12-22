// The practice's choices of a procedure code for each spoken kind of work, and its code for a finding without treatment (SCRIBE-2;
// docs/specs/scribe-structured-entry.md, section 4). Kept for the whole practice in the program's settings table (forksetting, docs/specs/fork-settings-table.md) and
// empty until the practice chooses: the program ships no list of codes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>Which teeth a choice is for.</summary>
	public enum WorkPosition {
		Any,
		Anterior,
		///<summary>Premolars and molars.</summary>
		Posterior,
		Premolar,
		Molar,
	}

	public enum WorkDentition {
		Any,
		Primary,
		Permanent,
	}

	///<summary>What a code depends on, of one item.</summary>
	public sealed class WorkFacts {
		///<summary>A key of WorkWords.</summary>
		public string WorkKey { get; }
		///<summary>As the database has it, or "".</summary>
		public string ToothNum { get; }
		///<summary>U or L, or "".</summary>
		public string Arch { get; }
		public int SurfaceCount { get; }

		public WorkFacts(string workKey,string toothNum="",string arch="",int surfaceCount=0) {
			WorkKey=workKey;
			ToothNum=toothNum;
			Arch=arch;
			SurfaceCount=surfaceCount;
		}
	}

	///<summary>One choice: this code for this kind of work, where its conditions hold. Immutable.</summary>
	public sealed class WorkCodeChoice {
		///<summary>A key of WorkWords.</summary>
		public string WorkKey { get; }
		///<summary>1 to 5, or 0 for any.</summary>
		public int SurfaceCount { get; }
		public WorkPosition Position { get; }
		///<summary>U or L, or "" for any.</summary>
		public string Arch { get; }
		public WorkDentition Dentition { get; }
		///<summary>procedurecode.ProcCode, of the practice's own list.</summary>
		public string ProcCode { get; }

		public WorkCodeChoice(string workKey,string procCode,int surfaceCount=0,WorkPosition position=WorkPosition.Any,string arch="",WorkDentition dentition=WorkDentition.Any) {
			WorkKey=workKey;
			ProcCode=procCode;
			SurfaceCount=surfaceCount;
			Position=position;
			Arch=arch;
			Dentition=dentition;
		}

		///<summary>The choice Remember makes: with the conditions a code of this kind of work commonly depends on (WorkWord.CodeFacts), as they are for this item, so that the
		///code of a two-surface filling is never taken for one of three.</summary>
		public static WorkCodeChoice Create(WorkFacts workFacts,string procCode) {
			WorkCodeFacts codeFacts=WorkWords.Find(workFacts.WorkKey)?.CodeFacts??WorkCodeFacts.None;
			WorkPosition position=WorkPosition.Any;
			if(Tooth.IsValidDB(workFacts.ToothNum)) {
				if((codeFacts&(WorkCodeFacts.Position|WorkCodeFacts.ToothType))!=0 && Tooth.IsAnterior(workFacts.ToothNum)) {
					position=WorkPosition.Anterior;
				}
				else if((codeFacts&WorkCodeFacts.Position)!=0) {
					position=WorkPosition.Posterior;
				}
				else if((codeFacts&WorkCodeFacts.ToothType)!=0) {
					position=Tooth.IsMolar(workFacts.ToothNum) ? WorkPosition.Molar : WorkPosition.Premolar;
				}
			}
			WorkDentition dentition=WorkDentition.Any;
			if((codeFacts&WorkCodeFacts.Dentition)!=0 && Tooth.IsValidDB(workFacts.ToothNum)) {
				dentition=Tooth.IsPrimary(workFacts.ToothNum) ? WorkDentition.Primary : WorkDentition.Permanent;
			}
			return new WorkCodeChoice(workFacts.WorkKey,procCode,(codeFacts&WorkCodeFacts.SurfaceCount)!=0 ? workFacts.SurfaceCount : 0,position,
				(codeFacts&WorkCodeFacts.Arch)!=0 ? workFacts.Arch : "",dentition);
		}

		///<summary>How many conditions it has: the choice with the most wins.</summary>
		public int CountConditions {
			get {
				return (SurfaceCount>0 ? 1 : 0)+(Position!=WorkPosition.Any ? 1 : 0)+(Arch!="" ? 1 : 0)+(Dentition!=WorkDentition.Any ? 1 : 0);
			}
		}

		public bool IsFor(WorkFacts workFacts) {
			return WorkKey==workFacts.WorkKey && (SurfaceCount==0 || SurfaceCount==workFacts.SurfaceCount) && (Arch=="" || Arch==workFacts.Arch) && IsAtPosition(workFacts.ToothNum)
				&& (Dentition==WorkDentition.Any || (Tooth.IsValidDB(workFacts.ToothNum) && Tooth.IsPrimary(workFacts.ToothNum)==(Dentition==WorkDentition.Primary)));
		}

		private bool IsAtPosition(string toothNum) {
			switch(Position) {
				case WorkPosition.Any:
					return true;
				case WorkPosition.Anterior:
					return Tooth.IsAnterior(toothNum);
				case WorkPosition.Posterior:
					return Tooth.IsPosterior(toothNum);
				case WorkPosition.Molar:
					return Tooth.IsMolar(toothNum);
				default:
					return Tooth.IsPosterior(toothNum) && !Tooth.IsMolar(toothNum);
			}
		}

		public bool HasSameConditions(WorkCodeChoice other) {
			return WorkKey==other.WorkKey && SurfaceCount==other.SurfaceCount && Position==other.Position && Arch==other.Arch && Dentition==other.Dentition;
		}
	}

	///<summary>The practice's choices. Immutable; the setup window and Remember make a new one and save it.</summary>
	public sealed class WorkCodeChoices {
		public const string KEY_CODES="DictationWorkCodes";
		public const string KEY_FINDING_CODE="DictationFindingCode";
		///<summary>The security log's name for these settings.</summary>
		public const string LOG_PREFIX="Dictation words";
		///<summary>procedurecode.ProcCode's column holds 15.</summary>
		private const int PROC_CODE_LENGTH_MAX=15;
		private static readonly char[] _arraySeparators={ '|',';','=' };

		public IReadOnlyList<WorkCodeChoice> ListChoices { get; }

		public WorkCodeChoices(IEnumerable<WorkCodeChoice>? choices=null) {
			ListChoices=(choices??Enumerable.Empty<WorkCodeChoice>()).ToList();
		}

		///<summary>The code chosen for these facts, or "". Of several choices the one with the most conditions; two of the same rank with different codes are no choice.</summary>
		public string Find(WorkFacts workFacts) {
			List<WorkCodeChoice> listFor=ListChoices.Where(x => x.IsFor(workFacts)).ToList();
			if(listFor.Count==0) {
				return "";
			}
			int countMost=listFor.Max(x => x.CountConditions);
			List<string> listCodes=listFor.Where(x => x.CountConditions==countMost).Select(x => x.ProcCode).Distinct(StringComparer.Ordinal).ToList();
			return listCodes.Count==1 ? listCodes[0] : "";
		}

		///<summary>These with one more, in the place of one with the same conditions.</summary>
		public WorkCodeChoices With(WorkCodeChoice choice) {
			return new WorkCodeChoices(ListChoices.Where(x => !x.HasSameConditions(choice)).Append(choice));
		}

		#region Text
		///<summary>"Composite|2|Posterior||Permanent=code;...", as it is stored.</summary>
		public string ToText() {
			return string.Join(";",ListChoices.Select(x => x.WorkKey+"|"+(x.SurfaceCount==0 ? "" : x.SurfaceCount.ToString(CultureInfo.InvariantCulture))+"|"
				+(x.Position==WorkPosition.Any ? "" : x.Position.ToString())+"|"+x.Arch+"|"+(x.Dentition==WorkDentition.Any ? "" : x.Dentition.ToString())+"="+x.ProcCode));
		}

		///<summary>Text that is not of the form as a whole is no choices, with isValid false: half of a practice's choices would be worse than none.</summary>
		public static WorkCodeChoices Parse(string? text,out bool isValid) {
			isValid=true;
			List<WorkCodeChoice> listChoices=new List<WorkCodeChoice>();
			foreach(string part in (text??"").Split(new[] { ';' },StringSplitOptions.RemoveEmptyEntries)) {
				WorkCodeChoice? choice=ParseOne(part);
				if(choice==null) {
					isValid=false;
					return new WorkCodeChoices();
				}
				listChoices.Add(choice);
			}
			return new WorkCodeChoices(listChoices);
		}

		private static WorkCodeChoice? ParseOne(string part) {
			string[] arrayHalves=part.Split('=');
			string[] arrayFields=arrayHalves[0].Split('|');
			if(arrayHalves.Length!=2 || arrayFields.Length!=5 || GetCodeProblem(arrayHalves[1])!="" || WorkWords.Find(arrayFields[0])==null
				|| (arrayFields[3]!="" && arrayFields[3]!="U" && arrayFields[3]!="L"))
			{
				return null;
			}
			int surfaceCount=0;
			if(arrayFields[1]!="" && (!int.TryParse(arrayFields[1],NumberStyles.None,CultureInfo.InvariantCulture,out surfaceCount) || surfaceCount<1 || surfaceCount>5)) {
				return null;
			}
			WorkPosition position=WorkPosition.Any;
			if(arrayFields[2]!="" && !TryParseName(arrayFields[2],out position)) {
				return null;
			}
			WorkDentition dentition=WorkDentition.Any;
			if(arrayFields[4]!="" && !TryParseName(arrayFields[4],out dentition)) {
				return null;
			}
			return new WorkCodeChoice(arrayFields[0],arrayHalves[1],surfaceCount,position,arrayFields[3],dentition);
		}

		private static bool TryParseName<T>(string text,out T value) where T:struct,Enum {
			return Enum.TryParse(text,out value) && Enum.IsDefined(typeof(T),value) && value.ToString()==text;
		}

		///<summary>Why this cannot be a stored code, or "".</summary>
		private static string GetCodeProblem(string? procCode) {
			if(string.IsNullOrWhiteSpace(procCode)) {
				return "Choose a procedure code.";
			}
			if(procCode.Length>PROC_CODE_LENGTH_MAX || procCode.IndexOfAny(_arraySeparators)>=0 || procCode.Any(x => char.IsControl(x))) {
				return "This procedure code cannot be kept for a spoken word: "+procCode;
			}
			return "";
		}
		#endregion Text

		#region Settings
		///<summary>The practice's choices from the settings cache. Never throws.</summary>
		public static WorkCodeChoices Load() {
			WorkCodeChoices workCodeChoices=Parse(ForkSettings.GetCachedOrDefault(KEY_CODES,""),out bool isValid);
			if(!isValid) {
				ODException.SwallowAnyException(() => Logger.WriteLine("The setting "+KEY_CODES+" cannot be read; no codes are chosen for spoken words.","Dictation"));
			}
			return workCodeChoices;
		}

		///<summary>The practice's code for a finding with no treatment planned ("" when it has none, which is the default: such a finding is a line in the note only).</summary>
		public static string LoadFindingCode() {
			return (ForkSettings.GetCachedOrDefault(KEY_FINDING_CODE,"")??"").Trim();
		}

		///<summary>Saves the choices for the practice; with the finding's code when it is given. True when something changed. Throws an ApplicationException to show, changing
		///nothing, for a user without the Setup permission, a code that cannot be kept, or more choices than the setting holds.</summary>
		public static bool Save(WorkCodeChoices workCodeChoices,string? findingCode=null) {
			Meth.NoCheckMiddleTierRole();
			foreach(string procCode in workCodeChoices.ListChoices.Select(x => x.ProcCode).Concat(string.IsNullOrEmpty(findingCode) ? new string[0] : new[] { findingCode! })) {
				string problem=GetCodeProblem(procCode);
				if(problem!="") {
					throw new ApplicationException(Lans.g("Dictation",problem));
				}
			}
			string text=workCodeChoices.ToText();
			if(text.Length>ForkSettings.VALUE_LENGTH_MAX) {
				throw new ApplicationException(Lans.g("Dictation","There are too many choices of codes for spoken words. Remove some in Setup."));
			}
			List<ForkSetting> listSettings=new List<ForkSetting> { new ForkSetting { SettingKey=KEY_CODES,SettingValue=text } };
			if(findingCode!=null) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_FINDING_CODE,SettingValue=findingCode });
			}
			//A missing row reads as "", so "" over none is no change.
			listSettings.RemoveAll(x => x.SettingValue=="" && string.IsNullOrEmpty(ForkSettings.GetValue(x.SettingKey)));
			return listSettings.Count>0 && ForkSettings.Save(listSettings,EnumPermType.Setup,LOG_PREFIX).Count>0;
		}
		#endregion Settings
	}
}
