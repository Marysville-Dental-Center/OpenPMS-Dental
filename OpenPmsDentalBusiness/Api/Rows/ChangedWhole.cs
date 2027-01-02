// A save that the OpenPMS API takes whole, and without the version that the window read: three states are put together just before it is sent, as the window opened it, as it is there, and as it is stored now.
// What was not touched here goes as it is stored now, so what somebody else changed stays (docs/port-notes/LOST-CHANGES.md). A save with a version goes through ChangedFields.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Rows {
	public static class ChangedWhole {
		public const string CodeChangedElsewhere="changed_elsewhere";
		private const int _countTriesMax=3;

		private const string FeatureAsReadCompared="AsReadCompared";
		///<summary>These take the value as it was read only where the server lists the feature AsReadCompared. Server 1.0.0 doesn't, and refuses a request with a member that it does not know: it gets the save as before.</summary>
		private static readonly ApiOperation[] _arraySinceAsReadCompared=new[] { ApiOperations.SaveMedicalHistory,ApiOperations.SetLanguagePat,ApiOperations.SetPayPeriodNote,ApiOperations.ReplaceOrthoChartTabs,
			ApiOperations.ReplaceSupplyProcCodes,ApiOperations.SaveInsBlueBookRules,ApiOperations.SaveOrthoChartColumns,ApiOperations.SetDefLinks,ApiOperations.SetEhrLabImages,ApiOperations.SetProgramLinkHiddenClinics,
			ApiOperations.SetRecallTypeTriggers };
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsAsReadComparedOverride { get; set; }

		///<summary>The server compares everything that a request says was read (its ETags, the members ending in "Old", an optional If-Match): the one sign for all that came after server 1.0.0. Without it none of them is
		///sent.</summary>
		public static bool IsAsReadCompared() {
			if(FuncIsAsReadComparedOverride!=null) {
				return FuncIsAsReadComparedOverride();
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,"/capabilities",FeatureAsReadCompared);
		}

		#region Saves
		///<summary>Saves body, a request with all its members, when it differs from bodyShown, the same as the window opened it. funcReadStored: the same as it is stored now. Returns what was saved; null when
		///nothing was changed here, and nothing is sent then. Throws ApiFieldsChangedException when the same was changed here and by somebody else; accepted, bodyShown has theirs, and actionTake gets each such
		///value (of a list the whole list to count as shown) for a caller that makes bodyShown anew at each try. The three are made by one function, so that what is the same is written the same.</summary>
		public static JsonObject? Save(ApiOperation apiOperation,string what,JsonObject body,JsonObject bodyShown,Func<JsonObject> funcReadStored,Action<JsonObject> actionSend,
			Action<string,JsonNode?>? actionTake=null)
		{
			if(GetNames(body,bodyShown).All(x => ChangedFields.IsSame(body[x],bodyShown[x]))) {
				return null;
			}
			JsonObject merged=new JsonObject();
			Try(what,() => {
				JsonObject bodyStored=funcReadStored();
				merged=Merge(apiOperation,what,body,bodyShown,bodyStored,actionTake);
				if(GetNames(merged,bodyStored).Any(x => !ChangedFields.IsSame(merged[x],bodyStored[x]))) {//else it is stored already: a try whose answer was lost, or somebody else entered the same
					actionSend(WithOld(apiOperation,merged,bodyStored));
				}
			});
			return merged;
		}

		///<summary>Runs a save that reads what is stored, compares it and sends. When the API answers that something was changed between that reading and the save, it runs again, and compares what is stored
		///by then.</summary>
		public static void Try(string what,Action actionReadAndSend) {
			for(int i=1;;i++) {
				try {
					actionReadAndSend();
					return;
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeChangedElsewhere) {
					if(i>=_countTriesMax) {
						throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
					}
				}
			}
		}

		///<summary>The request with the value as it was read beside each member that the operation takes it for ("NoteOld" beside "Note"), so that the API compares once more as it writes. The one place for it:
		///the generated client tells which. bodyStored: only its members are told.</summary>
		public static JsonObject WithOld(ApiOperation apiOperation,JsonObject body,JsonObject bodyStored) {
			if(_arraySinceAsReadCompared.Contains(apiOperation) && !IsAsReadCompared()) {
				return body.DeepClone().AsObject();
			}
			return WithOld(body,bodyStored,x => apiOperation.TypeRequest?.GetProperty(x)!=null);
		}

		public static JsonObject WithOld(JsonObject body,JsonObject bodyStored,Func<string,bool> funcIsTaken) {
			JsonObject bodySent=body.DeepClone().AsObject();
			foreach(string name in body.Select(x => x.Key).Where(x => bodyStored.ContainsKey(x) && funcIsTaken(x+"Old"))) {
				bodySent[name+"Old"]=bodyStored[name]?.DeepClone();
			}
			return bodySent;
		}
		#endregion Saves

		#region Merging
		///<summary>What is to be stored. A list of values (codes, clinics) is a set: what was added here comes to what is stored now, and what was taken out here goes. A list of records is merged record by record,
		///each known by its first member, and its order is one thing more. Anything else is one value.</summary>
		public static JsonObject Merge(ApiOperation apiOperation,string what,JsonObject body,JsonObject bodyShown,JsonObject bodyStored,Action<string,JsonNode?>? actionTake=null) {
			JsonObject merged=new JsonObject();
			List<KeyValuePair<string,JsonNode?>> listElsewhere=new List<KeyValuePair<string,JsonNode?>>();
			List<Action> listAccept=new List<Action>();
			foreach(string name in GetNames(body,bodyShown)) {
				JsonNode? typed=body[name];
				JsonNode? shown=bodyShown[name];
				JsonNode? stored=bodyStored[name];
				if(ChangedFields.IsSame(typed,shown)) {
					merged[name]=stored?.DeepClone();
					continue;
				}
				if(ChangedFields.IsSame(stored,shown) || ChangedFields.IsSame(stored,typed)) {
					merged[name]=typed?.DeepClone();
					continue;
				}
				if(new[] { typed,shown,stored }.All(x => IsList(x) && !HasTwice(GetItems(x)))) {
					List<JsonNode?> listTyped=GetItems(typed);
					List<JsonNode?> listShown=GetItems(shown);
					List<JsonNode?> listStored=GetItems(stored);
					if(listTyped.Concat(listShown).Concat(listStored).All(x => !(x is JsonObject))) {
						merged[name]=ToArray(MergeSet(listTyped,listShown,listStored));
						continue;
					}
					(List<JsonNode?> listMerged,List<string> listKeys,bool isOrder)=MergeRecords(listTyped,listShown,listStored);
					if(listKeys.Count==0 && !isOrder) {
						merged[name]=ToArray(listMerged);
						continue;
					}
					listAccept.Add(() => {
						JsonArray taken=ToArray(TakeRecords(listShown,listStored,listKeys,isOrder));
						bodyShown[name]=taken;
						actionTake?.Invoke(name,taken);
					});
				}
				else {
					listAccept.Add(() => {
						bodyShown[name]=stored?.DeepClone();
						actionTake?.Invoke(name,stored);
					});
				}
				listElsewhere.Add(KeyValuePair.Create(name,stored?.DeepClone()));
			}
			if(listElsewhere.Count>0) {
				throw new ApiFieldsChangedException(apiOperation,what,listElsewhere,() => listAccept.ForEach(x => x()));
			}
			return merged;
		}

		private static List<JsonNode?> MergeSet(List<JsonNode?> listTyped,List<JsonNode?> listShown,List<JsonNode?> listStored) {
			HashSet<string> hashSetTyped=ToKeys(listTyped);
			HashSet<string> hashSetShown=ToKeys(listShown);
			HashSet<string> hashSetStored=ToKeys(listStored);
			return listStored.Where(x => hashSetTyped.Contains(ToText(x)) || !hashSetShown.Contains(ToText(x)))
				.Concat(listTyped.Where(x => !hashSetShown.Contains(ToText(x)) && !hashSetStored.Contains(ToText(x)))).ToList();
		}

		///<summary>listKeys: the records that were changed here and by somebody else, or changed by one and taken out by the other. isOrder: both changed the order.</summary>
		private static (List<JsonNode?> listMerged,List<string> listKeys,bool isOrder) MergeRecords(List<JsonNode?> listTyped,List<JsonNode?> listShown,List<JsonNode?> listStored) {
			Dictionary<string,JsonNode?> dictTyped=ToDictionary(listTyped);
			Dictionary<string,JsonNode?> dictShown=ToDictionary(listShown);
			Dictionary<string,JsonNode?> dictStored=ToDictionary(listStored);
			List<string> listKeys=new List<string>();
			Dictionary<string,JsonNode?> dictMerged=new Dictionary<string,JsonNode?>(StringComparer.Ordinal);
			foreach(string key in dictStored.Keys.Union(dictTyped.Keys).Union(dictShown.Keys)) {
				JsonNode? typed=dictTyped.GetValueOrDefault(key);
				JsonNode? shown=dictShown.GetValueOrDefault(key);
				JsonNode? stored=dictStored.GetValueOrDefault(key);
				if(!ChangedFields.IsSame(typed,shown) && !ChangedFields.IsSame(stored,shown) && !ChangedFields.IsSame(stored,typed)) {
					listKeys.Add(key);
					continue;
				}
				JsonNode? merged=ChangedFields.IsSame(typed,shown) ? stored : typed;
				if(merged!=null) {
					dictMerged[key]=merged;
				}
			}
			//The order of those that all three have.
			List<string> GetOrder(List<JsonNode?> list) => list.Select(GetKey).Where(x => dictTyped.ContainsKey(x) && dictShown.ContainsKey(x) && dictStored.ContainsKey(x)).ToList();
			bool isOrderTyped=!GetOrder(listTyped).SequenceEqual(GetOrder(listShown));
			bool isOrder=isOrderTyped && !GetOrder(listStored).SequenceEqual(GetOrder(listShown)) && !GetOrder(listStored).SequenceEqual(GetOrder(listTyped));
			List<JsonNode?> listFirst=isOrderTyped ? listTyped : listStored;
			List<JsonNode?> listMerged=listFirst.Concat(isOrderTyped ? listStored : listTyped).Select(GetKey).Distinct().Where(x => dictMerged.ContainsKey(x)).Select(x => dictMerged[x]).ToList();
			listMerged.AddRange(listTyped.Where(x => GetKey(x)==""));//new here: it has no number yet
			return (listMerged,listKeys,isOrder);
		}

		///<summary>What the window counts as shown after "Yes": these records, and the order when it was asked about, as they are stored. The rest as it was, so that what somebody else did beside them stays.</summary>
		private static List<JsonNode?> TakeRecords(List<JsonNode?> listShown,List<JsonNode?> listStored,List<string> listKeys,bool isOrder) {
			Dictionary<string,JsonNode?> dictStored=ToDictionary(listStored);
			List<JsonNode?> listTaken=listShown.Where(x => !listKeys.Contains(GetKey(x)) || dictStored.ContainsKey(GetKey(x))).Select(x => listKeys.Contains(GetKey(x)) ? dictStored[GetKey(x)] : x).ToList();
			HashSet<string> hashSetTaken=listTaken.Select(GetKey).ToHashSet();
			listTaken.AddRange(listStored.Where(x => listKeys.Contains(GetKey(x)) && !hashSetTaken.Contains(GetKey(x))));
			if(isOrder) {
				List<string> listOrder=listStored.Select(GetKey).ToList();
				listTaken=listTaken.OrderBy(x => listOrder.Contains(GetKey(x)) ? listOrder.IndexOf(GetKey(x)) : int.MaxValue).ToList();
			}
			return listTaken;
		}
		#endregion Merging

		#region Json
		private static List<string> GetNames(JsonObject jsonObject1,JsonObject jsonObject2) {
			return jsonObject1.Select(x => x.Key).Union(jsonObject2.Select(x => x.Key)).ToList();
		}

		private static bool IsList(JsonNode? jsonNode) {
			return jsonNode==null || jsonNode is JsonArray;
		}

		private static List<JsonNode?> GetItems(JsonNode? jsonNode) {
			return jsonNode is JsonArray jsonArray ? jsonArray.ToList() : new List<JsonNode?>();
		}

		private static JsonArray ToArray(List<JsonNode?> listItems) {
			return new JsonArray(listItems.Select(x => x?.DeepClone()).ToArray());
		}

		private static string ToText(JsonNode? jsonNode) {
			return jsonNode?.ToJsonString()??"null";
		}

		private static HashSet<string> ToKeys(List<JsonNode?> listItems) {
			return listItems.Select(ToText).ToHashSet(StringComparer.Ordinal);
		}

		///<summary>Two records with one number can't be told from each other: such a list is one value.</summary>
		private static bool HasTwice(List<JsonNode?> listItems) {
			List<string> listKeys=listItems.Select(GetKey).Where(x => x!="").ToList();
			return listKeys.Distinct().Count()!=listKeys.Count;
		}

		///<summary>By the first member. "" for a record that has no number yet.</summary>
		private static string GetKey(JsonNode? jsonNode) {
			JsonNode? key=(jsonNode as JsonObject)?.FirstOrDefault().Value;
			return key==null ? "" : ToText(key);
		}

		private static Dictionary<string,JsonNode?> ToDictionary(List<JsonNode?> listItems) {
			return listItems.Where(x => GetKey(x)!="").ToDictionary(GetKey,x => x,StringComparer.Ordinal);
		}
		#endregion Json
	}
}
