// SEAT-DATE-3 (docs/specs/seat-date-claims.md, section 6): the value of a setting of the type ProcedureCodeGroups (the OpenPMS API's
// SystemProcedureCodeGroup, OpenPMS-Dental-API 3a34a92): an array of groups, each a Name, its PrepCodes and its SeatCodes, a code written as the
// practice's ProcCode and a preparation code also as a range "first-last", both ends of one length, compared as text. This class is the editor
// behind the code groups window: the groups as rows of three texts (a code list written "A, B-C"), Add, Delete, codes added from the picker, the
// checks made before the value is sent (a name given and unique, each code or range well formed, a preparation code in one group only, the
// specification's limits), the API's field errors by group, and the row's summary. Members of a group this build does not know are kept, and a
// group whose texts were not changed is written back exactly as it came. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The three columns of a code group.</summary>
	public enum ProcedureCodeGroupColumn {
		Name,
		PrepCodes,
		SeatCodes,
	}

	///<summary>One group as the window edits it: the name and the two code lists as typed.</summary>
	public sealed class ProcedureCodeGroupRow {
		public string Name { get; set; }="";
		///<summary>The preparation codes and ranges, written "A, B-C".</summary>
		public string PrepCodesText { get; set; }="";
		///<summary>The seat codes, written "A, B".</summary>
		public string SeatCodesText { get; set; }="";
		///<summary>The group as it came (null for a group added here), kept with every member.</summary>
		internal JsonObject? JsonObjectOriginal { get; set; }
		internal string NameOriginal { get; set; }="";
		internal string PrepCodesTextOriginal { get; set; }="";
		internal string SeatCodesTextOriginal { get; set; }="";

		public string GetText(ProcedureCodeGroupColumn column) {
			switch(column) {
				case ProcedureCodeGroupColumn.PrepCodes:
					return PrepCodesText;
				case ProcedureCodeGroupColumn.SeatCodes:
					return SeatCodesText;
			}
			return Name;
		}

		public void SetText(ProcedureCodeGroupColumn column,string text) {
			text??="";
			switch(column) {
				case ProcedureCodeGroupColumn.PrepCodes:
					PrepCodesText=text;
					return;
				case ProcedureCodeGroupColumn.SeatCodes:
					SeatCodesText=text;
					return;
			}
			Name=text;
		}
	}

	///<summary>Something wrong with the groups: the group it is under (GroupIndex -1 for the setting as a whole) and the text for staff.</summary>
	public sealed class ProcedureCodeGroupProblem {
		public int GroupIndex { get; }
		///<summary>How the group is named in the text: its name, or "Row n" for a group without one.</summary>
		public string GroupName { get; }
		public string Text { get; }

		public ProcedureCodeGroupProblem(int groupIndex,string groupName,string text) {
			GroupIndex=groupIndex;
			GroupName=groupName;
			Text=text;
		}

		public override string ToString() {
			return GroupIndex<0 ? Text : GroupName+": "+Text;
		}
	}

	///<summary>The groups of a ProcedureCodeGroups value as rows, edited and checked, and the value built back.</summary>
	public sealed class ProcedureCodeGroupsEditor {
		///<summary>The type's name in the settings catalog.</summary>
		public const string TypeName="ProcedureCodeGroups";
		public const int MaxNameLength=100;
		public const int MaxPrepCodes=200;
		public const int MaxSeatCodes=50;
		///<summary>A code, as procedurecode.ProcCode holds it.</summary>
		public const int MaxCodeLength=15;
		///<summary>The most groups this editor takes (the specification sets no limit; a bound for what the API sends).</summary>
		public const int MaxGroups=500;
		private static readonly Regex _regexDash=new Regex(@"\s*-\s*",RegexOptions.CultureInvariant);

		public List<ProcedureCodeGroupRow> Rows { get; }=new List<ProcedureCodeGroupRow>();

		///<summary>The value as rows; anything that is not a group (a value of another shape) is left out, which only a read-only view meets: the row
		///of such a value is read only (IsValue).</summary>
		public static ProcedureCodeGroupsEditor FromValue(JsonNode? jsonNode) {
			ProcedureCodeGroupsEditor procedureCodeGroupsEditor=new ProcedureCodeGroupsEditor();
			if(!(jsonNode is JsonArray jsonArray)) {
				return procedureCodeGroupsEditor;
			}
			foreach(JsonNode? jsonNodeItem in jsonArray.Take(MaxGroups)) {
				if(!(jsonNodeItem is JsonObject jsonObject)) {
					continue;
				}
				ProcedureCodeGroupRow procedureCodeGroupRow=new ProcedureCodeGroupRow();
				procedureCodeGroupRow.JsonObjectOriginal=(JsonObject)jsonObject.DeepClone();
				procedureCodeGroupRow.Name=GetString(jsonObject["Name"]);
				procedureCodeGroupRow.PrepCodesText=FormatCodes(GetStrings(jsonObject["PrepCodes"]));
				procedureCodeGroupRow.SeatCodesText=FormatCodes(GetStrings(jsonObject["SeatCodes"]));
				procedureCodeGroupRow.NameOriginal=procedureCodeGroupRow.Name;
				procedureCodeGroupRow.PrepCodesTextOriginal=procedureCodeGroupRow.PrepCodesText;
				procedureCodeGroupRow.SeatCodesTextOriginal=procedureCodeGroupRow.SeatCodesText;
				procedureCodeGroupsEditor.Rows.Add(procedureCodeGroupRow);
			}
			return procedureCodeGroupsEditor;
		}

		///<summary>Whether a value is of the type: an array of objects, each with a text Name and arrays of texts PrepCodes and SeatCodes. The limits
		///are not checked here (the window checks them before a save; the API again).</summary>
		public static bool IsValue(JsonNode? jsonNode) {
			if(!(jsonNode is JsonArray jsonArray) || jsonArray.Count>MaxGroups) {
				return false;
			}
			foreach(JsonNode? jsonNodeItem in jsonArray) {
				if(!(jsonNodeItem is JsonObject jsonObject)) {
					return false;
				}
				if(!(jsonObject["Name"] is JsonValue jsonValueName) || !jsonValueName.TryGetValue(out string? _)) {
					return false;
				}
				foreach(string member in new[] { "PrepCodes","SeatCodes" }) {
					if(!(jsonObject[member] is JsonArray jsonArrayCodes)
						|| !jsonArrayCodes.All(x => x is JsonValue jsonValueCode && jsonValueCode.TryGetValue(out string? _)))
					{
						return false;
					}
				}
			}
			return true;
		}

		///<summary>The groups' names, in order ("" for a group without one).</summary>
		public static List<string> GetNames(JsonNode? jsonNode) {
			if(!(jsonNode is JsonArray jsonArray)) {
				return new List<string>();
			}
			return jsonArray.Take(MaxGroups).Select(x => x is JsonObject jsonObject ? ApiTransport.CleanText(GetString(jsonObject["Name"]),MaxNameLength) : "")
				.ToList();
		}

		///<summary>The row's value in a line: "5 groups: Crowns, Bridges, Veneers", "1 group: Crowns", "No groups". funcFits says whether a text fits
		///where it is shown (null: at most ApiSettingsEditor.MaxShownLength characters); the names that do not fit end in "...".</summary>
		public static string GetSummary(IReadOnlyList<string> listNames,Func<string,bool>? funcFits=null) {
			funcFits??=x => x.Length<=ApiSettingsEditor.MaxShownLength;
			if(listNames.Count==0) {
				return "No groups";
			}
			string head=listNames.Count==1 ? "1 group" : listNames.Count.ToString(CultureInfo.CurrentCulture)+" groups";
			List<string> listShown=listNames.Select(x => x=="" ? "(no name)" : x).ToList();
			string all=head+": "+string.Join(", ",listShown);
			if(funcFits(all)) {
				return all;
			}
			for(int count=listShown.Count-1;count>=1;count--) {
				string text=head+": "+string.Join(", ",listShown.Take(count))+", ...";
				if(funcFits(text)) {
					return text;
				}
			}
			return head;
		}

		///<summary>A code list as the window shows it: "A, B-C".</summary>
		public static string FormatCodes(IEnumerable<string> listCodes) {
			return string.Join(", ",listCodes);
		}

		///<summary>A typed code list as its items: split at commas, semicolons and line ends, each trimmed, a range's dash without spaces around it
		///("A - B" is "A-B"), empty items and exact repeats left out.</summary>
		public static List<string> SplitCodes(string text) {
			List<string> listCodes=new List<string>();
			foreach(string part in (text??"").Split(new[] { ',',';','\r','\n' },StringSplitOptions.RemoveEmptyEntries)) {
				string code=_regexDash.Replace(part.Trim(),"-");
				if(code!="" && !listCodes.Contains(code,StringComparer.Ordinal)) {
					listCodes.Add(code);
				}
			}
			return listCodes;
		}

		#region Editing
		///<summary>A new group at the end, without a name or codes; its index.</summary>
		public int Add() {
			Rows.Add(new ProcedureCodeGroupRow());
			return Rows.Count-1;
		}

		public void Delete(int index) {
			if(index>=0 && index<Rows.Count) {
				Rows.RemoveAt(index);
			}
		}

		///<summary>The picker's codes added to a group's code list, after the codes it has (one already listed, or inside a listed range, is not added
		///again); the list's new text.</summary>
		public string AddCodes(int index,ProcedureCodeGroupColumn column,IEnumerable<string> listCodesPicked) {
			ProcedureCodeGroupRow procedureCodeGroupRow=Rows[index];
			if(column==ProcedureCodeGroupColumn.Name) {
				return procedureCodeGroupRow.Name;
			}
			List<string> listCodes=SplitCodes(procedureCodeGroupRow.GetText(column));
			foreach(string code in listCodesPicked.Select(x => (x??"").Trim()).Where(x => x!="")) {
				if(listCodes.Any(x => IsCodeIn(code,x))) {
					continue;
				}
				listCodes.Add(code);
			}
			string text=FormatCodes(listCodes);
			procedureCodeGroupRow.SetText(column,text);
			return text;
		}

		///<summary>Whether a code is an item of a list: the item itself, or inside the item's range (ends of the code's length).</summary>
		private static bool IsCodeIn(string code,string item) {
			if(string.Equals(code,item,StringComparison.Ordinal)) {
				return true;
			}
			if(!TryGetRange(item,out string first,out string last) || first.Length!=code.Length) {
				return false;
			}
			return string.CompareOrdinal(first,code)<=0 && string.CompareOrdinal(code,last)<=0;
		}

		///<summary>A range's two ends; false for a single code or what is not a range.</summary>
		private static bool TryGetRange(string item,out string first,out string last) {
			first="";
			last="";
			string[] arrayParts=item.Split('-');
			if(arrayParts.Length!=2 || arrayParts[0]=="" || arrayParts[1]=="") {
				return false;
			}
			first=arrayParts[0];
			last=arrayParts[1];
			return true;
		}
		#endregion Editing

		#region Checks
		///<summary>How a group is named in a problem: its name, or "Row n" (counting from 1) for one without a name.</summary>
		public string GetGroupName(int index) {
			string name=index>=0 && index<Rows.Count ? Rows[index].Name.Trim() : "";
			return name=="" ? "Row "+(index+1).ToString(CultureInfo.CurrentCulture) : ApiTransport.CleanText(name,MaxNameLength);
		}

		///<summary>What is wrong with the groups, each under its group, in the groups' order: a name given, at most MaxNameLength characters, unique
		///(without regard to case); at least one preparation code and one seat code, at most MaxPrepCodes and MaxSeatCodes; each preparation item a
		///code or a range "first-last" whose ends are codes of one length, the first not after the last; each seat item one code; a code at most
		///MaxCodeLength characters, without spaces; a preparation code in one group only (a code or range of one group inside a code or range of
		///another, ends of one length). Empty when the groups can be sent.</summary>
		public List<ProcedureCodeGroupProblem> Check() {
			List<ProcedureCodeGroupProblem> listProblems=new List<ProcedureCodeGroupProblem>();
			//(group index, item, first, last) of every well-formed preparation item, for the one-group-only check.
			List<(int index,string item,string first,string last)> listPrepItems=new List<(int,string,string,string)>();
			for(int i=0;i<Rows.Count;i++) {
				ProcedureCodeGroupRow procedureCodeGroupRow=Rows[i];
				List<string> listGroupProblems=new List<string>();
				string name=procedureCodeGroupRow.Name.Trim();
				if(name=="") {
					listGroupProblems.Add("A name is needed.");
				}
				else if(name.Any(char.IsControl)) {
					listGroupProblems.Add("The name has a character that is not allowed.");
				}
				else if(name.Length>MaxNameLength) {
					listGroupProblems.Add("The name is longer than "+MaxNameLength.ToString(CultureInfo.CurrentCulture)+" characters.");
				}
				else {
					int indexSameName=Rows.Take(i).ToList().FindIndex(x => string.Equals(x.Name.Trim(),name,StringComparison.OrdinalIgnoreCase));
					if(indexSameName>=0) {
						listGroupProblems.Add("Row "+(indexSameName+1).ToString(CultureInfo.CurrentCulture)+" has the same name.");
					}
				}
				List<string> listPrep=SplitCodes(procedureCodeGroupRow.PrepCodesText);
				List<string> listSeat=SplitCodes(procedureCodeGroupRow.SeatCodesText);
				if(listPrep.Count==0) {
					listGroupProblems.Add("A preparation code is needed.");
				}
				else if(listPrep.Count>MaxPrepCodes) {
					listGroupProblems.Add("At most "+MaxPrepCodes.ToString(CultureInfo.CurrentCulture)+" preparation codes and ranges.");
				}
				if(listSeat.Count==0) {
					listGroupProblems.Add("A seat code is needed.");
				}
				else if(listSeat.Count>MaxSeatCodes) {
					listGroupProblems.Add("At most "+MaxSeatCodes.ToString(CultureInfo.CurrentCulture)+" seat codes.");
				}
				foreach(string item in listPrep) {
					string problem=CheckPrepItem(item,out string first,out string last);
					if(problem!="") {
						listGroupProblems.Add(problem);
						continue;
					}
					foreach((int index,string item,string first,string last) prepItem in listPrepItems.Where(x => x.index!=i && x.first.Length==first.Length)) {
						if(string.CompareOrdinal(first,prepItem.last)<=0 && string.CompareOrdinal(prepItem.first,last)<=0) {
							listGroupProblems.Add(Shown(item)+" is also in the preparation codes of "+GetGroupName(prepItem.index)
								+(prepItem.item==item ? "" : " ("+Shown(prepItem.item)+")")+"; a code may be in one group only.");
							break;
						}
					}
					listPrepItems.Add((i,item,first,last));
				}
				foreach(string item in listSeat) {
					string problem=CheckSeatItem(item);
					if(problem!="") {
						listGroupProblems.Add(problem);
					}
				}
				listProblems.AddRange(listGroupProblems.Select(x => new ProcedureCodeGroupProblem(i,GetGroupName(i),x)));
			}
			return listProblems;
		}

		///<summary>An item as a problem quotes it, bounded.</summary>
		private static string Shown(string item) {
			return "\""+ApiTransport.CleanText(item,40)+"\"";
		}

		///<summary>"" for a code or a range (its ends), else what is wrong with it.</summary>
		private static string CheckPrepItem(string item,out string first,out string last) {
			first=item;
			last=item;
			if(item.Any(x => char.IsWhiteSpace(x) || char.IsControl(x))) {
				return Shown(item)+" is not a code or a range: write the codes with commas between them.";
			}
			if(!item.Contains('-')) {
				return item.Length>MaxCodeLength ? Shown(item)+" is longer than a code ("+MaxCodeLength.ToString(CultureInfo.CurrentCulture)+" characters)." : "";
			}
			if(!TryGetRange(item,out first,out last)) {
				first=item;
				last=item;
				return Shown(item)+" is not a code or a range: a range is two codes with a dash between them.";
			}
			if(first.Length>MaxCodeLength || last.Length>MaxCodeLength) {
				return Shown(item)+": a code of the range is longer than a code ("+MaxCodeLength.ToString(CultureInfo.CurrentCulture)+" characters).";
			}
			if(first.Length!=last.Length) {
				return Shown(item)+": both ends of a range need the same number of characters.";
			}
			if(string.CompareOrdinal(first,last)>0) {
				return Shown(item)+": the first code of the range comes after the last.";
			}
			return "";
		}

		private static string CheckSeatItem(string item) {
			if(item.Any(x => char.IsWhiteSpace(x) || char.IsControl(x))) {
				return Shown(item)+" is not a code: write the codes with commas between them.";
			}
			if(item.Contains('-')) {
				return Shown(item)+": a seat code is one code, not a range.";
			}
			if(item.Length>MaxCodeLength) {
				return Shown(item)+" is longer than a code ("+MaxCodeLength.ToString(CultureInfo.CurrentCulture)+" characters).";
			}
			return "";
		}

		///<summary>The problems as the window and a message show them: one line per group, its problems after its name, in the groups' order.</summary>
		public static string GetProblemText(IEnumerable<ProcedureCodeGroupProblem> listProblems) {
			List<string> listLines=new List<string>();
			foreach(IGrouping<int,ProcedureCodeGroupProblem> grouping in listProblems.GroupBy(x => x.GroupIndex).OrderBy(x => x.Key)) {
				string texts=string.Join(" ",grouping.Select(x => x.Text));
				listLines.Add(grouping.Key<0 ? texts : grouping.First().GroupName+": "+texts);
			}
			return string.Join(Environment.NewLine,listLines);
		}

		///<summary>The groups as the API takes them, or false with the problems (Check). A group whose texts were not changed is written as it came;
		///a changed one keeps the members this build does not know.</summary>
		public bool TryBuild(out JsonArray jsonArray,out List<ProcedureCodeGroupProblem> listProblems) {
			jsonArray=new JsonArray();
			listProblems=Check();
			if(listProblems.Count>0) {
				return false;
			}
			foreach(ProcedureCodeGroupRow procedureCodeGroupRow in Rows) {
				JsonObject jsonObject=procedureCodeGroupRow.JsonObjectOriginal==null ? new JsonObject()
					: (JsonObject)procedureCodeGroupRow.JsonObjectOriginal.DeepClone();
				bool isNew=procedureCodeGroupRow.JsonObjectOriginal==null;
				if(isNew || procedureCodeGroupRow.Name!=procedureCodeGroupRow.NameOriginal) {
					jsonObject["Name"]=procedureCodeGroupRow.Name.Trim();
				}
				if(isNew || procedureCodeGroupRow.PrepCodesText!=procedureCodeGroupRow.PrepCodesTextOriginal) {
					jsonObject["PrepCodes"]=ToArray(SplitCodes(procedureCodeGroupRow.PrepCodesText));
				}
				if(isNew || procedureCodeGroupRow.SeatCodesText!=procedureCodeGroupRow.SeatCodesTextOriginal) {
					jsonObject["SeatCodes"]=ToArray(SplitCodes(procedureCodeGroupRow.SeatCodesText));
				}
				jsonArray.Add(jsonObject);
			}
			return true;
		}

		private static JsonArray ToArray(List<string> listCodes) {
			return new JsonArray(listCodes.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}
		#endregion Checks

		#region Field errors
		///<summary>The API's field errors of a refused save (422 invalid_setting_value) that are about this setting, each under its group: a field
		///"key[2]..." (with or without the request's "Values." first, as the specification writes "Settings.Steps[1].TemplateNum") under the group of
		///that index, named by listNames (the value sent); the key alone under the setting as a whole (GroupIndex -1). A field about another key is
		///left out.</summary>
		public static List<ProcedureCodeGroupProblem> GetFieldErrors(string key,IReadOnlyList<string> listNames,IEnumerable<ApiFieldError> listFieldErrors) {
			List<ProcedureCodeGroupProblem> listProblems=new List<ProcedureCodeGroupProblem>();
			foreach(ApiFieldError apiFieldError in listFieldErrors) {
				string field=apiFieldError.Field.StartsWith("Values.",StringComparison.Ordinal) ? apiFieldError.Field.Substring("Values.".Length) : apiFieldError.Field;
				string message=ApiTransport.CleanText(apiFieldError.Message,500);
				if(message=="") {
					message="This value cannot be saved.";
				}
				if(field==key) {
					listProblems.Add(new ProcedureCodeGroupProblem(-1,"",message));
					continue;
				}
				if(!field.StartsWith(key+"[",StringComparison.Ordinal)) {
					continue;
				}
				string rest=field.Substring(key.Length+1);
				int indexEnd=rest.IndexOf(']');
				if(indexEnd<=0 || !int.TryParse(rest.Substring(0,indexEnd),NumberStyles.None,CultureInfo.InvariantCulture,out int index)) {
					listProblems.Add(new ProcedureCodeGroupProblem(-1,"",message));
					continue;
				}
				string member=rest.Substring(indexEnd+1).TrimStart('.');
				int indexMemberEnd=member.IndexOfAny(new[] { '[','.' });
				member=indexMemberEnd<0 ? member : member.Substring(0,indexMemberEnd);
				string what=member=="PrepCodes" ? "Preparation codes: " : member=="SeatCodes" ? "Seat codes: " : member=="Name" ? "Name: " : "";
				string groupName=index<listNames.Count && listNames[index]!="" ? listNames[index] : "Row "+(index+1).ToString(CultureInfo.CurrentCulture);
				listProblems.Add(new ProcedureCodeGroupProblem(index,groupName,what+message));
			}
			return listProblems;
		}
		#endregion Field errors

		private static string GetString(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : "";
		}

		private static List<string> GetStrings(JsonNode? jsonNode) {
			List<string> listItems=new List<string>();
			if(!(jsonNode is JsonArray jsonArray)) {
				return listItems;
			}
			foreach(JsonNode? jsonNodeItem in jsonArray) {
				if(jsonNodeItem is JsonValue jsonValue && jsonValue.TryGetValue(out string? item) && item!=null) {
					listItems.Add(item);
				}
			}
			return listItems;
		}
	}
}
