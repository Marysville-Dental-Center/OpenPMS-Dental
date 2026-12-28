// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, section 7): what a setup window does with a save the OpenPMS API refused: the row the list shows is again
// what is stored, the user reads why, and the window stays open.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>Runs a window's save. Only the API's refusals are caught (ApiException); any other failure is thrown as before.</summary>
	public static class SetupListRefusal {
		///<summary>Runs the save. False when it was refused: refusal is what the user reads ("" when the user answered No to a question, and nothing is to be
		///shown).</summary>
		public static bool TrySave(Action action,out string refusal) {
			refusal="";
			try {
				action();
				return true;
			}
			catch(ApiConfirmDeclinedException) {
				return false;
			}
			catch(ApiException ex) {
				refusal=GetText(ex);
				return false;
			}
		}

		///<summary>The same, for the row a window edits in place: refused, the row's columns are those of rowOld again, since the list behind the window shows
		///that row.</summary>
		public static bool TrySave<T>(Action action,T row,T rowOld,out string refusal) where T:TableBase {
			if(TrySave(action,out refusal)) {
				return true;
			}
			CopyColumns(rowOld,row);
			return false;
		}

		///<summary>The row as a window loaded it, for the save's old row and for a refusal.</summary>
		public static T CopyOf<T>(T row) where T:TableBase,new() {
			T rowCopy=new T();
			CopyColumns(row,rowCopy);
			return rowCopy;
		}

		///<summary>Every field of the class itself, which are its columns and what the program keeps beside them.</summary>
		public static void CopyColumns<T>(T rowFrom,T rowTo) where T:TableBase {
			rowTo.TakeColumnsNotKnown(rowFrom);
			foreach(FieldInfo fieldInfo in TableColumns.GetFields(typeof(T)).Where(x => x.DeclaringType==typeof(T))) {
				if(!fieldInfo.IsInitOnly) {
					fieldInfo.SetValue(rowTo,fieldInfo.GetValue(rowFrom));
				}
			}
		}

		///<summary>The API's words: the messages of the fields refused when it gave any, else the problem's own sentence.</summary>
		public static string GetText(ApiException apiException) {
			List<string> listMessages=apiException.FieldErrors.Select(x => x.Message=="" ? x.Field+": "+x.Code : x.Message).Distinct().ToList();
			return listMessages.Count==0 ? apiException.Message : string.Join("\r\n",listMessages);
		}

		///<summary>The names of the records that use a row, as the program's own messages list them; a record whose name the user may not see is named by its
		///kind and number, and those the API only counts are counted.</summary>
		public static string GetUsedBy(ApiInUseException apiInUseException,string separator) {
			List<string> listNames=apiInUseException.UsedBy.Select(x => string.IsNullOrEmpty(x.Name)
				? x.Kind.ToLowerInvariant()+" "+x.Num.ToString(System.Globalization.CultureInfo.InvariantCulture) : x.Name!).ToList();
			long countMore=apiInUseException.Count-listNames.Count;
			if(countMore>0) {
				listNames.Add(Lans.g("SetupLists","and")+" "+countMore.ToString(System.Globalization.CultureInfo.InvariantCulture)+" "+Lans.g("SetupLists","more"));
			}
			return string.Join(separator,listNames);
		}
	}
}
