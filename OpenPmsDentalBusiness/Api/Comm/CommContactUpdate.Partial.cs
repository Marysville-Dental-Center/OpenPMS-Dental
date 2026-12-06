// CRM-1: the request body of updateCommContact, which takes null as "clear this field" while the shared JSON options leave nulls out
// (docs/specs/crm.md, section 11.6). A hand-written partial declaration beside the generated type (Generated/ApiModels.g.cs, not edited) with the
// fields to send as null and a converter that writes exactly the fields set and those, by their specification names.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api {
	[JsonConverter(typeof(CommContactUpdateJsonConverter))]
	public partial class CommContactUpdate {
		///<summary>The specification's names of the fields every field of updateCommContact has (FName ... FollowUpAt), in the order they are written.
		///</summary>
		public static IReadOnlyList<string> FieldNames { get; }=Array.AsReadOnly(new[] { "FName","LName","Preferred","Email","Birthdate","Gender",
			"Address","Address2","City","State","Zip","ReferralSource","AssignedUserNum","FollowUpAt" });

		private readonly HashSet<string> _hashSetToClear=new HashSet<string>(StringComparer.Ordinal);

		///<summary>The fields sent as null (cleared: an emptied detail, unassigned, no follow-up). A field with a value set is sent with it instead.
		///</summary>
		[JsonIgnore]
		public IReadOnlyCollection<string> FieldsToClear {
			get {
				return _hashSetToClear;
			}
		}

		///<summary>Sends the field (a name of FieldNames) as null. Throws ArgumentException for a name updateCommContact does not have.</summary>
		public void Clear(string fieldName) {
			if(!FieldNames.Contains(fieldName)) {
				throw new ArgumentException("updateCommContact has no field "+fieldName+".",nameof(fieldName));
			}
			_hashSetToClear.Add(fieldName);
		}

		///<summary>Whether the field is sent as null.</summary>
		public bool IsCleared(string fieldName) {
			return _hashSetToClear.Contains(fieldName);
		}

		///<summary>The number of fields the body sends (set or cleared); the specification needs at least one.</summary>
		public int CountFieldsSent() {
			int count=0;
			foreach(string fieldName in FieldNames) {
				if(GetValue(fieldName)!=null || _hashSetToClear.Contains(fieldName)) {
					count++;
				}
			}
			return count;
		}

		///<summary>The field's value, or null when it is not set.</summary>
		public object? GetValue(string fieldName) {
			switch(fieldName) {
				case "FName": return FName;
				case "LName": return LName;
				case "Preferred": return Preferred;
				case "Email": return Email;
				case "Birthdate": return Birthdate;
				case "Gender": return Gender;
				case "Address": return Address;
				case "Address2": return Address2;
				case "City": return City;
				case "State": return State;
				case "Zip": return Zip;
				case "ReferralSource": return ReferralSource;
				case "AssignedUserNum": return AssignedUserNum;
				case "FollowUpAt": return FollowUpAt;
				default: throw new ArgumentException("updateCommContact has no field "+fieldName+".",nameof(fieldName));
			}
		}
	}

	///<summary>Writes a CommContactUpdate: each field with a value, then null for each field to clear, never a field that is neither. Dates as the
	///specification's date (yyyy-MM-dd) and date-time (ISO 8601 with its offset). Reading one is not needed and refused.</summary>
	public sealed class CommContactUpdateJsonConverter:JsonConverter<CommContactUpdate> {
		public override CommContactUpdate Read(ref Utf8JsonReader reader,Type typeToConvert,JsonSerializerOptions options) {
			throw new NotSupportedException("A CommContactUpdate is only sent, never read.");
		}

		public override void Write(Utf8JsonWriter writer,CommContactUpdate value,JsonSerializerOptions options) {
			writer.WriteStartObject();
			foreach(string fieldName in CommContactUpdate.FieldNames) {
				object? objectValue=value.GetValue(fieldName);
				if(objectValue==null) {
					if(value.IsCleared(fieldName)) {
						writer.WriteNull(fieldName);
					}
					continue;
				}
				switch(objectValue) {
					case string text:
						writer.WriteString(fieldName,text);
						break;
					case long number:
						writer.WriteNumber(fieldName,number);
						break;
					case DateOnly dateOnly:
						writer.WriteString(fieldName,dateOnly.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
						break;
					case DateTimeOffset dateTimeOffset:
						writer.WriteString(fieldName,dateTimeOffset.ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture));
						break;
					default:
						throw new JsonException("updateCommContact's "+fieldName+" has an unexpected type.");
				}
			}
			writer.WriteEndObject();
		}
	}
}
