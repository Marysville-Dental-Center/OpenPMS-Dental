// MA-ROUTE (docs/specs/api-rows.md, section 3): the texts of a request of its own, in the form in which the program's own save stores them. A row's texts are put in that form by ApiRowValues, column by column.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api.Rows {
	public static class ApiTexts {
		///<summary>From this character on there are signs that the database's columns don't hold: halves of an emoji (SOut.StringParam). No letter and no file as text has one.</summary>
		private const char FIRST_SIGN='\uD800';

		///<summary>Puts one sign in the place of each that the columns can't hold (an emoji), in every text of the body, which is changed itself. Every save of a practice's rows goes through here
		///(ApiKeptSave); texts and e-mails to patients do not, which keep them.</summary>
		public static JsonObject Clean(JsonObject body) {
			CleanNode(body);
			return body;
		}

		private static void CleanNode(JsonNode? jsonNode) {
			if(jsonNode is JsonObject jsonObject) {
				foreach(string name in jsonObject.Select(x => x.Key).ToList()) {
					if(TryClean(jsonObject[name],out string text)) {
						jsonObject[name]=text;
					}
					else {
						CleanNode(jsonObject[name]);
					}
				}
			}
			else if(jsonNode is JsonArray jsonArray) {
				for(int i=0;i<jsonArray.Count;i++) {
					if(TryClean(jsonArray[i],out string text)) {
						jsonArray[i]=text;
					}
					else {
						CleanNode(jsonArray[i]);
					}
				}
			}
		}

		private static bool TryClean(JsonNode? jsonNode,out string textClean) {
			textClean="";
			if(!(jsonNode is JsonValue jsonValue) || jsonValue.GetValueKind()!=JsonValueKind.String || !jsonValue.TryGetValue(out string? text) || text==null || !text.Any(x => x>=FIRST_SIGN)) {
				return false;
			}
			textClean=SOut.StringParam(text);
			return textClean!=text;
		}
	}
}
