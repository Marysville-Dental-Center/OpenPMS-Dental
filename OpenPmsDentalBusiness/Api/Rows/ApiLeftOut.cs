// API-ROWS (docs/specs/api-rows.md, section 3, "A field that is left out"): the columns that an answer of the OpenPMS API may be without, and what such a column is to the program: not known here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClearinghouse=OpenPmsDentalBusiness.Clearinghouse;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>A column that is left out of an answer is not known here: it is never read as an empty value, never compared and never sent back, unless a person changed it. Which columns may be
	///left out is said here and nowhere else; a missing column that is not named makes the answer unusable (invalid_answer).
	///The names are by class because the specification does not mark them yet. When it does, the generated row tables say it (as they say a column's kind), and _dictColumns goes.</summary>
	public static class ApiLeftOut {
		private static readonly Dictionary<Type,string[]> _dictColumns=new Dictionary<Type,string[]> {
			[typeof(Account)]=new[] { nameof(Account.BankNumber) },
			[typeof(DbClaim)]=new[] { nameof(DbClaim.ClaimIdentifier) },//the practice's prefix can name a birth date
			[typeof(DbClearinghouse)]=new[] { nameof(DbClearinghouse.ISA02),nameof(DbClearinghouse.ISA04),nameof(DbClearinghouse.SenderTIN),nameof(DbClearinghouse.LocationID) },
			[typeof(Clinic)]=new[] { nameof(Clinic.BankNumber) },
			[typeof(EhrProvKey)]=new[] { nameof(EhrProvKey.ProvKey) },
			[typeof(CommlogHist)]=new[] { nameof(CommlogHist.HistSource) },//there is one value only, WrapUp, the enum's 0: a server may leave it out
			[typeof(Employee)]=new[] { nameof(Employee.PayrollID),nameof(Employee.WirelessPhone),nameof(Employee.EmailPersonal) },
			[typeof(Patient)]=new[] { nameof(Patient.Birthdate) },
			[typeof(Pref)]=new[] { nameof(Pref.ValueString) },
			[typeof(ProgramProperty)]=new[] { nameof(ProgramProperty.PropertyValue) },
			[typeof(Provider)]=new[] { nameof(Provider.SSN),nameof(Provider.Birthdate),nameof(Provider.HourlyProdGoalAmt),nameof(Provider.MedicaidID) },
			[typeof(Referral)]=new[] { nameof(Referral.SSN) },
			[typeof(Screen)]=new[] { nameof(Screen.Birthdate) },
			[typeof(UserOdPref)]=new[] { nameof(UserOdPref.ValueString) },//only a password: _dictKindsSayingSo
			[typeof(Userod)]=new[] { nameof(Userod.PasswordIsStrong),nameof(Userod.DateTFail),nameof(Userod.FailedAttempts),nameof(Userod.DomainUser),nameof(Userod.IsPasswordResetRequired),
				nameof(Userod.DateTLastLogin) },
		};

		///<summary>Of the classes whose rows say themselves whether a value was not told: the columns of which one is true then. Any other row without the value makes the answer unusable. A row that has its
		///value is read as it is, whatever they say: they are stored columns too.</summary>
		private static readonly Dictionary<Type,string[]> _dictColumnsSayingSo=new Dictionary<Type,string[]> {
			[typeof(ProgramProperty)]=new[] { nameof(ProgramProperty.IsMasked),nameof(ProgramProperty.IsHighSecurity) },
		};

		///<summary>The same for classes whose rows say it by their kind: the column of the kind, and the kind that comes without its value.</summary>
		private static readonly Dictionary<Type,(string column,string kind)> _dictKindsSayingSo=new Dictionary<Type,(string column,string kind)> {
			[typeof(UserOdPref)]=(nameof(UserOdPref.FkeyType),nameof(UserOdFkeyType.ProgramPassword)),//a user's own password for a program link: stored, and never answered
		};

		///<summary>Enums that an old row can hold a number without a name for, and that the answer then leaves out, where other tables' are null. That is known: the program's row has the enum's 0, as null gives it.</summary>
		private static readonly Dictionary<Type,string[]> _dictColumnsNoName=new Dictionary<Type,string[]> {
			[typeof(ProcMultiVisit)]=new[] { nameof(ProcMultiVisit.ProcStatus) },
		};

		///<summary>Tests only: other columns than those named.</summary>
		public static Func<Type,string[]>? FuncColumnsOverride { get; set; }

		public static IReadOnlyCollection<Type> Types => _dictColumns.Keys;

		public static IReadOnlyList<string> GetColumns(Type typeRow) {
			if(FuncColumnsOverride!=null) {
				return FuncColumnsOverride(typeRow);
			}
			return _dictColumns.TryGetValue(typeRow,out string[]? arrayColumns) ? arrayColumns : Array.Empty<string>();
		}

		///<summary>Whether the answer is without this column, and may be.</summary>
		public static bool IsLeftOut(ApiRowField apiRowField,JsonObject jsonObjectAnswer) {
			//A text that is null: only a value that is not given is; an empty one is "".
			return (!jsonObjectAnswer.TryGetPropertyValue(apiRowField.Column.Name,out JsonNode? jsonNode) || (jsonNode==null && apiRowField.Column.Kind==ApiRowKind.Text)) && GetColumns(apiRowField.FieldInfo.DeclaringType!).Contains(apiRowField.Column.Name,StringComparer.Ordinal)
				&& (!_dictColumnsSayingSo.TryGetValue(apiRowField.FieldInfo.DeclaringType!,out string[]? arraySayingSo) || arraySayingSo.Any(x => IsTrue(jsonObjectAnswer[x])))
				&& (!_dictKindsSayingSo.TryGetValue(apiRowField.FieldInfo.DeclaringType!,out (string column,string kind) sayingSo) || IsText(jsonObjectAnswer[sayingSo.column],sayingSo.kind));
		}

		private static bool IsTrue(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out bool isTrue) && isTrue;
		}

		private static bool IsText(JsonNode? jsonNode,string text) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? value) && value==text;
		}

		///<summary>Whether this column, missing in an answer, means that the row holds a number without a name.</summary>
		public static bool IsNoNameWhenMissing(ApiRowField apiRowField) {
			return _dictColumnsNoName.TryGetValue(apiRowField.FieldInfo.DeclaringType!,out string[]? arrayColumns) && arrayColumns.Contains(apiRowField.Column.Name,StringComparer.Ordinal);
		}

		///<summary>Whether the row came without this column, and nobody typed one since.</summary>
		public static bool IsNotKnown(ApiRowField apiRowField,TableBase row) {
			return row.IsColumnNotKnown(apiRowField.Column.Name) && IsEmpty(apiRowField.GetValue(row));
		}

		///<summary>The same by the column's name, for a row of any class.</summary>
		public static bool IsNotKnown(TableBase row,string column) {
			return row.IsColumnNotKnown(column) && IsEmpty(TableColumns.GetField(row.GetType(),column)?.GetValue(row));
		}

		private static bool IsEmpty(object? value) {
			return value==null || (value is string text ? text=="" : value.Equals(Activator.CreateInstance(value.GetType())));
		}

		///<summary>Whether a column that the API's row is without goes with a save: only when the person changed it. rowOpened: the row as the window opened with it; null when the caller has none,
		///and then only what was typed into a row that came without the column is known to be a change.</summary>
		public static bool IsChangedByUser(ApiRowField apiRowField,TableBase rowNew,TableBase? rowOpened) {
			if(rowOpened!=null) {
				return ApiRowValues.IsChanged(apiRowField,rowNew,rowOpened);
			}
			return rowNew.IsColumnNotKnown(apiRowField.Column.Name) && !IsNotKnown(apiRowField,rowNew);
		}

		///<summary>For a record saved whole: takes out of the request what the API's record is without and the person did not change, at every level, and out of what the window opened with whatever
		///the API's record is without, so that it is not compared. Rows of a list are matched by the member they start with. What stays in the request is what the person typed.</summary>
		public static void TakeOut(Type typeRow,JsonObject jsonObjectBody,JsonObject? jsonObjectOpened,JsonObject jsonObjectAnswer) {
			foreach(string column in GetColumns(typeRow).Where(x => !jsonObjectAnswer.ContainsKey(x))) {
				if(jsonObjectOpened==null || JsonNode.DeepEquals(jsonObjectBody[column],jsonObjectOpened[column])) {
					jsonObjectBody.Remove(column);
				}
				jsonObjectOpened?.Remove(column);
			}
			foreach((string name,JsonArray jsonArrayBody) in jsonObjectBody.Where(x => x.Value is JsonArray).Select(x => (x.Key,x.Value!.AsArray())).ToList()) {
				foreach(JsonObject jsonObjectItem in jsonArrayBody.OfType<JsonObject>()) {
					string nameKey=jsonObjectItem.First().Key;
					JsonObject? jsonObjectItemAnswer=FindItem(jsonObjectAnswer[name],nameKey,jsonObjectItem[nameKey]);
					if(jsonObjectItemAnswer!=null) {//else a new one
						TakeOut(typeRow,jsonObjectItem,FindItem(jsonObjectOpened?[name],nameKey,jsonObjectItem[nameKey]),jsonObjectItemAnswer);
					}
				}
			}
		}

		private static JsonObject? FindItem(JsonNode? jsonNodeList,string nameKey,JsonNode? jsonNodeKey) {
			return (jsonNodeList as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => jsonNodeKey!=null && JsonNode.DeepEquals(x[nameKey],jsonNodeKey));
		}
	}
}
