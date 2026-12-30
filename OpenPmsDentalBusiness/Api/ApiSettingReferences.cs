// API-SET-1 (docs/specs/api-practice-settings.md, section 3): the practice's records a setting of the OpenPMS API's catalog may name (a Reference or
// ReferenceList entry): users, providers, clinics, operatories, appointment types, task lists, definitions of a category, carriers, eForm definitions
// and problem definitions. The settings windows pick from them and show a number by its name. The program reads them from its caches; the tests and
// the gallery give fictional lists. A kind this build does not know, or a definition category it does not have, is shown read only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One record a reference setting may name: its number, its name as shown, and whether it is hidden (a hidden record is offered only when the
	///setting names it already).</summary>
	public sealed class ApiSettingChoice {
		public long Num { get; }
		public string Name { get; }
		public bool IsHidden { get; }

		public ApiSettingChoice(long num,string name,bool isHidden=false) {
			Num=num;
			Name=name;
			IsHidden=isHidden;
		}

		public override string ToString() {
			return IsHidden ? Name+" (hidden)" : Name;
		}
	}

	///<summary>The records of each reference kind, read once per window (lazily, kind by kind). Thread-safe for reads after construction.</summary>
	public sealed class ApiSettingReferences {
		///<summary>The reference kinds of the specification's SystemSettingReferenceKind this build picks from; any other is shown read only.</summary>
		public static IReadOnlyList<string> KnownKinds { get; }=Array.AsReadOnly(new[] { "User","Provider","Clinic","Operatory","AppointmentType",
			"TaskList","Definition","Carrier","EFormDef","DiseaseDef" });
		///<summary>The most records one list offers; a longer list is cut (a carrier list can be long).</summary>
		public const int MaxChoices=5000;
		private readonly Func<string,string,List<ApiSettingChoice>> _funcLoad;
		private readonly Func<string,bool> _funcIsCategoryKnown;
		private readonly object _lock=new object();
		private readonly Dictionary<string,List<ApiSettingChoice>> _dictLoaded=new Dictionary<string,List<ApiSettingChoice>>(StringComparer.Ordinal);

		///<summary>funcLoad(kind, definitionCategory) reads a kind's records; funcIsCategoryKnown says whether a definition category exists here.</summary>
		public ApiSettingReferences(Func<string,string,List<ApiSettingChoice>> funcLoad,Func<string,bool> funcIsCategoryKnown) {
			_funcLoad=funcLoad;
			_funcIsCategoryKnown=funcIsCategoryKnown;
		}

		///<summary>Fixed lists, for the tests and the gallery: by kind ("User"), or "Definition:" and the category ("Definition:TaskPriorities").</summary>
		public static ApiSettingReferences FromLists(Dictionary<string,List<ApiSettingChoice>> dictLists) {
			Dictionary<string,List<ApiSettingChoice>> dictCopy=dictLists.ToDictionary(x => x.Key,x => x.Value.ToList(),StringComparer.Ordinal);
			return new ApiSettingReferences((kind,category) => dictCopy.TryGetValue(GetCacheKey(kind,category),out List<ApiSettingChoice>? list) ? list.ToList()
				: new List<ApiSettingChoice>(),
				category => dictCopy.Keys.Any(x => x=="Definition:"+category));
		}

		///<summary>No records read (no database): every kind this build knows is still editable where the window picks on its own (the Workflow
		///window's pickers); a record is shown by its number.</summary>
		public static ApiSettingReferences None { get; }=new ApiSettingReferences((kind,category) => new List<ApiSettingChoice>(),IsDefCat);

		///<summary>The program's records, from the caches of this database.</summary>
		public static ApiSettingReferences ForThisDatabase() {
			return new ApiSettingReferences(LoadFromCaches,IsDefCat);
		}

		///<summary>Whether this build picks records of the kind (and, for a Definition, of the category).</summary>
		public bool IsKnown(string? kind,string? definitionCategory) {
			if(kind==null || !KnownKinds.Contains(kind,StringComparer.Ordinal)) {
				return false;
			}
			if(kind=="Definition") {
				return !string.IsNullOrEmpty(definitionCategory) && _funcIsCategoryKnown(definitionCategory!);
			}
			return true;
		}

		///<summary>The records of the kind, in the order the program lists them; empty for a kind this build does not know.</summary>
		public List<ApiSettingChoice> GetChoices(string? kind,string? definitionCategory) {
			if(!IsKnown(kind,definitionCategory)) {
				return new List<ApiSettingChoice>();
			}
			string key=GetCacheKey(kind!,definitionCategory??"");
			lock(_lock) {
				if(_dictLoaded.TryGetValue(key,out List<ApiSettingChoice>? listLoaded)) {
					return listLoaded.ToList();
				}
			}
			List<ApiSettingChoice> list=_funcLoad(kind!,kind=="Definition" ? definitionCategory! : "").Take(MaxChoices).ToList();
			lock(_lock) {
				_dictLoaded[key]=list;
			}
			return list.ToList();
		}

		///<summary>A record's name as a row shows it: its name ("(hidden)" after a hidden one), else the kind's word and the number ("Task list 12") when
		///this computer does not have it.</summary>
		public string GetName(string? kind,string? definitionCategory,long num) {
			ApiSettingChoice? apiSettingChoice=GetChoices(kind,definitionCategory).FirstOrDefault(x => x.Num==num);
			if(apiSettingChoice!=null) {
				return apiSettingChoice.ToString();
			}
			return GetKindText(kind)+" "+num.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>A kind's word at the start of a phrase ("Task list"); "Record" for a kind this build does not know.</summary>
		public static string GetKindText(string? kind) {
			switch(kind) {
				case "User": return "User";
				case "Provider": return "Provider";
				case "Clinic": return "Clinic";
				case "Operatory": return "Operatory";
				case "AppointmentType": return "Appointment type";
				case "TaskList": return "Task list";
				case "Definition": return "Definition";
				case "Carrier": return "Carrier";
				case "EFormDef": return "eForm";
				case "DiseaseDef": return "Problem";
			}
			return "Record";
		}

		private static string GetCacheKey(string kind,string category) {
			return kind=="Definition" ? "Definition:"+category : kind;
		}

		private static bool IsDefCat(string category) {
			return category!="" && category.All(char.IsLetter) && Enum.TryParse(category,ignoreCase:false,out DefCat _);
		}

		private static List<ApiSettingChoice> LoadFromCaches(string kind,string category) {
			switch(kind) {
				case "User":
					return Userods.GetDeepCopy().OrderBy(x => x.UserName,StringComparer.CurrentCultureIgnoreCase)
						.Select(x => new ApiSettingChoice(x.UserNum,x.UserName,x.IsHidden)).ToList();
				case "Provider":
					return Providers.GetDeepCopy().Select(x => new ApiSettingChoice(x.ProvNum,x.Abbr,x.IsHidden)).ToList();
				case "Clinic":
					return Clinics.GetDeepCopy().Select(x => new ApiSettingChoice(x.ClinicNum,x.Abbr,x.IsHidden)).ToList();
				case "Operatory":
					return Operatories.GetDeepCopy().Select(x => new ApiSettingChoice(x.OperatoryNum,x.OpName,x.IsHidden)).ToList();
				case "AppointmentType":
					return AppointmentTypes.GetDeepCopy().Select(x => new ApiSettingChoice(x.AppointmentTypeNum,x.AppointmentTypeName,x.IsHidden)).ToList();
				case "TaskList":
					return TasksArea.TaskClickReads.GetAllLists().OrderBy(x => x.Descript,StringComparer.CurrentCultureIgnoreCase)
						.Select(x => new ApiSettingChoice(x.TaskListNum,x.Descript,x.TaskListStatus==TaskListStatusEnum.Archived)).ToList();
				case "Definition":
					if(!IsDefCat(category)) {
						return new List<ApiSettingChoice>();
					}
					return Defs.GetDefsForCategory((DefCat)Enum.Parse(typeof(DefCat),category,ignoreCase:false))
						.Select(x => new ApiSettingChoice(x.DefNum,x.ItemName,x.IsHidden)).ToList();
				case "Carrier":
					return Carriers.GetWhere(x => true).OrderBy(x => x.CarrierName,StringComparer.CurrentCultureIgnoreCase)
						.Select(x => new ApiSettingChoice(x.CarrierNum,x.CarrierName,x.IsHidden)).ToList();
				case "EFormDef":
					return EFormDefs.GetDeepCopy().Select(x => new ApiSettingChoice(x.EFormDefNum,x.Description)).ToList();
				case "DiseaseDef":
					return DiseaseDefs.GetDeepCopy().Select(x => new ApiSettingChoice(x.DiseaseDefNum,x.DiseaseName,x.IsHidden)).ToList();
			}
			return new List<ApiSettingChoice>();
		}
	}
}
