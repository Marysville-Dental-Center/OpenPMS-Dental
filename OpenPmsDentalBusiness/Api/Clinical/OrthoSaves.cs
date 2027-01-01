// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.8 and 4.6): the orthodontic chart through the OpenPMS API: today's row, what changed on the chart in one save, the
// tabs and columns, the hardware charted, and the order of its kinds and prescriptions.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class OrthoSaves {
		#region The chart
		///<summary>Today's row for the user who holds the chart, unless one of today has a value in the columns shown (listFieldNames).</summary>
		public static void OpenDay(long patNum,List<string> listFieldNames) {
			ClinicalCalls.Save<OrthoChartWhole>(new object(),ApiOperations.StartOrthoChartDay,new StartOrthoChartDayRequest { PatNum=patNum,Do="Open",FieldNames=listFieldNames });
		}

		///<summary>The row that OpenDay made is new, as the one the program makes: the chart shows a row without a value only then.</summary>
		public static void MarkNewDay(List<OrthoChartRow> listOrthoChartRows,DateTime dateToday) {
			OrthoChartRow? orthoChartRow=listOrthoChartRows.FindLast(x => x.DateTimeService.Date==dateToday.Date && x.ListOrthoCharts.TrueForAll(y => string.IsNullOrWhiteSpace(y.FieldValue)));
			if(orthoChartRow!=null) {
				orthoChartRow.IsNew=true;
			}
		}

		///<summary>Today's rows without a value go. The chart stays the user's. apiSigner: who signs since Change User, null for the signed-in user.</summary>
		public static void CloseDay(long patNum,ApiSigner? apiSigner=null) {
			ClinicalCalls.Save<OrthoChartWhole>(new object(),ApiOperations.StartOrthoChartDay,new StartOrthoChartDayRequest { PatNum=patNum,Do="Close" },
				listSigners:apiSigner==null ? null : new[] { apiSigner });
		}

		///<summary>A copy of the rows with their cells, to tell later what changed.</summary>
		public static List<OrthoChartRow> CopyRows(List<OrthoChartRow> listOrthoChartRows) {
			return listOrthoChartRows.Select(x => new OrthoChartRow { OrthoChartRowNum=x.OrthoChartRowNum,PatNum=x.PatNum,DateTimeService=x.DateTimeService,UserNum=x.UserNum,
				ProvNum=x.ProvNum,Signature=x.Signature,ListOrthoCharts=x.ListOrthoCharts.Select(y => y.Clone()).ToList() }).ToList();
		}

		///<summary>How many people the save takes who signed in with Change User.</summary>
		public const int MAX_SIGNERS=10;

		///<summary>Saves what changed since the chart was loaded (listLoaded, from CopyRows), of the columns there are now; the API keeps no row without a value. A row with a
		///number below 1 is new. isTakenOver: another user has just taken the chart, and it stays theirs. saved: the window. apiSigners: who signed in there with Change User: each
		///row that changed names its own person, by its UserNum.</summary>
		public static void SaveChart(object saved,long patNum,List<OrthoChartRow> listOrthoChartRows,List<OrthoChartRow> listLoaded,List<DisplayField> listDisplayFields,
			bool isTakenOver=false,TimeSpan? timeout=null,ApiSigners? apiSigners=null)
		{
			SaveOrthoChartRequest saveOrthoChartRequest=MakeRequest(patNum,listOrthoChartRows,listLoaded,listDisplayFields);
			if(isTakenOver) {
				saveOrthoChartRequest.TakenOver=true;
			}
			List<ApiSigner> listSigners=apiSigners?.GetAll()??new List<ApiSigner>();
			if(listSigners.Count>0) {
				long userNumSignedIn=ClinicalCalls.GetSession().UserNum;
				long userNumNow=apiSigners!.Get()?.UserNum??userNumSignedIn;
				foreach(OrthoChartRowSave orthoChartRowSave in saveOrthoChartRequest.Rows) {
					if(orthoChartRowSave.SignerUserNum!=userNumSignedIn && !listSigners.Exists(x => x.UserNum==orthoChartRowSave.SignerUserNum)) {
						orthoChartRowSave.SignerUserNum=userNumNow;//a stored row of somebody else
					}
				}
			}
			else {
				saveOrthoChartRequest.Rows.ForEach(x => x.SignerUserNum=null);
			}
			ClinicalCalls.Save<OrthoChartWhole>(saved,ApiOperations.SaveOrthoChart,saveOrthoChartRequest,timeout:timeout,listSigners:listSigners);
		}

		///<summary>SignerUserNum of each row is the one it has in the program.</summary>
		private static SaveOrthoChartRequest MakeRequest(long patNum,List<OrthoChartRow> listOrthoChartRows,List<OrthoChartRow> listLoaded,List<DisplayField> listDisplayFields) {
			SaveOrthoChartRequest saveOrthoChartRequest=new SaveOrthoChartRequest { PatNum=patNum,
				DeletedRows=listLoaded.Where(x => !listOrthoChartRows.Exists(y => y.OrthoChartRowNum==x.OrthoChartRowNum)).Select(x => x.OrthoChartRowNum).ToList() };
			HashSet<string> hashSetColumns=GetColumns(listDisplayFields);
			foreach(OrthoChartRow orthoChartRow in listOrthoChartRows) {
				OrthoChartRow? orthoChartRowLoaded=orthoChartRow.OrthoChartRowNum>0 ? listLoaded.Find(x => x.OrthoChartRowNum==orthoChartRow.OrthoChartRowNum) : null;
				OrthoChartRowSave orthoChartRowSave=new OrthoChartRowSave { SignerUserNum=orthoChartRow.UserNum,
					Cells=GetChangedCells(orthoChartRow,orthoChartRowLoaded,hashSetColumns) };
				if((orthoChartRow.Signature??"")!=(orthoChartRowLoaded?.Signature??"")) {
					orthoChartRowSave.Signature=ToSignature(orthoChartRow.Signature);
				}
				if(orthoChartRowLoaded==null) {
					if(orthoChartRowSave.Cells.Count==0) {
						continue;//a new row without a value is not kept
					}
					orthoChartRowSave.DateTimeService=PracticeClock.ToApi(orthoChartRow.DateTimeService);
				}
				else {
					orthoChartRowSave.OrthoChartRowNum=orthoChartRow.OrthoChartRowNum;
				}
				if(orthoChartRow.ProvNum!=(orthoChartRowLoaded?.ProvNum??0) && orthoChartRow.ProvNum>0) {
					orthoChartRowSave.ProvNum=orthoChartRow.ProvNum;
				}
				if(orthoChartRowLoaded==null || orthoChartRowSave.Cells.Count>0 || orthoChartRowSave.Signature!=null || orthoChartRowSave.ProvNum!=null) {
					saveOrthoChartRequest.Rows.Add(orthoChartRowSave);
				}
			}
			return saveOrthoChartRequest;
		}

		///<summary>The cells whose value differs; one that is gone is sent empty, which removes it.</summary>
		private static List<OrthoChartRowSaveCellsItem> GetChangedCells(OrthoChartRow orthoChartRow,OrthoChartRow? orthoChartRowLoaded,HashSet<string> hashSetColumns) {
			Dictionary<string,string> dictNow=GetValues(orthoChartRow,hashSetColumns);
			Dictionary<string,string> dictLoaded=orthoChartRowLoaded==null ? new Dictionary<string,string>() : GetValues(orthoChartRowLoaded,hashSetColumns);
			return dictNow.Keys.Union(dictLoaded.Keys)
				.Select(x => (name:x,valueNew:dictNow.TryGetValue(x,out string? value) ? value : "",valueOld:dictLoaded.TryGetValue(x,out string? valueLoaded) ? valueLoaded : ""))
				.Where(x => x.valueNew!=x.valueOld).Select(x => new OrthoChartRowSaveCellsItem { FieldName=x.name,FieldValue=x.valueNew }).ToList();
		}

		///<summary>What SaveChart would save, for a user whose save did not go through: a line for each date and column. "" when nothing was changed.</summary>
		public static string GetTextOfChanges(List<OrthoChartRow> listOrthoChartRows,List<OrthoChartRow> listLoaded,List<DisplayField> listDisplayFields) {
			HashSet<string> hashSetColumns=GetColumns(listDisplayFields);
			List<string> listLines=new List<string>();
			foreach(OrthoChartRow orthoChartRow in listOrthoChartRows.OrderBy(x => x.DateTimeService)) {
				OrthoChartRow? orthoChartRowLoaded=orthoChartRow.OrthoChartRowNum>0 ? listLoaded.Find(x => x.OrthoChartRowNum==orthoChartRow.OrthoChartRowNum) : null;
				string date=orthoChartRow.DateTimeService.ToShortDateString();
				foreach(OrthoChartRowSaveCellsItem orthoChartRowSaveCellsItem in GetChangedCells(orthoChartRow,orthoChartRowLoaded,hashSetColumns)) {
					string column=listDisplayFields.Find(x => x.Description==orthoChartRowSaveCellsItem.FieldName)?.DescriptionOverride??"";
					listLines.Add(date+", "+(column=="" ? orthoChartRowSaveCellsItem.FieldName : column)+": "
						+(orthoChartRowSaveCellsItem.FieldValue=="" ? Lans.g("FormOrthoChart","(emptied)") : orthoChartRowSaveCellsItem.FieldValue));
				}
				if((orthoChartRow.Signature??"")!=(orthoChartRowLoaded?.Signature??"") && !string.IsNullOrEmpty(orthoChartRow.Signature)) {
					listLines.Add(date+", "+Lans.g("FormOrthoChart","the signature"));
				}
				if(orthoChartRowLoaded!=null && orthoChartRow.ProvNum!=orthoChartRowLoaded.ProvNum && orthoChartRow.ProvNum>0) {
					listLines.Add(date+", "+Lans.g("FormOrthoChart","Provider")+": "+Providers.GetAbbr(orthoChartRow.ProvNum));
				}
			}
			listLines.AddRange(listLoaded.Where(x => !listOrthoChartRows.Exists(y => y.OrthoChartRowNum==x.OrthoChartRowNum) && GetValues(x,hashSetColumns).Values.Any(y => y!=""))
				.OrderBy(x => x.DateTimeService).Select(x => x.DateTimeService.ToShortDateString()+", "+Lans.g("FormOrthoChart","the row was deleted")));
			return string.Join("\r\n",listLines);
		}

		///<summary>The signature and the provider are the row's own, not cells.</summary>
		private static HashSet<string> GetColumns(List<DisplayField> listDisplayFields) {
			return new HashSet<string>(listDisplayFields.Where(x => x.InternalName!="Signature" && x.InternalName!="Provider").Select(x => x.Description),StringComparer.Ordinal);
		}

		private static Dictionary<string,string> GetValues(OrthoChartRow orthoChartRow,HashSet<string> hashSetColumns) {
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(OrthoChart orthoChart in orthoChartRow.ListOrthoCharts.Where(x => hashSetColumns.Contains(x.FieldName))) {
				dictValues.TryAdd(orthoChart.FieldName,orthoChart.FieldValue??"");//the chart shows the first of two of a name
			}
			return dictValues;
		}

		///<summary>The signature as the box sealed it over the row as it is saved, which the API checks.</summary>
		private static OrthoChartRowSaveSignature ToSignature(string? signature) {
			//"1:" and the text for a pad's, "0:" for the others (FormOrthoChart.OrthoSignature).
			return signature==null || signature.Length<3 ? new OrthoChartRowSaveSignature { Clear=true }
				: new OrthoChartRowSaveSignature { Sealed=signature.Substring(2),SigIsTopaz=signature[0]=='1' };
		}
		#endregion The chart

		#region Tabs and columns
		private const string TAB="Tab#";
		private const string EXISTING="Existing";
		private const string KEY="Key";

		///<summary>The tabs as a whole. listOrthoChartTabsOld: as the window loaded them; after "Yes" it has what was taken over. funcReadStored: as they are stored now: a tab that somebody else added or
		///changed stays so. New ones get their number, and each its place.</summary>
		public static void SaveTabs(List<OrthoChartTab> listOrthoChartTabs,List<OrthoChartTab> listOrthoChartTabsOld,Func<List<OrthoChartTab>> funcReadStored) {
			const string ITEMS=nameof(ReplaceOrthoChartTabsRequest.Items);
			ApiOperation apiOperation=ApiOperations.ReplaceOrthoChartTabs;
			JsonObject ToBody(IEnumerable<OrthoChartTab> enumerableOrthoChartTabs) => new JsonObject { [ITEMS]=new JsonArray(enumerableOrthoChartTabs.Select(x => (JsonNode?)new JsonObject {
				[nameof(OrthoChartTab.OrthoChartTabNum)]=ClinicalCalls.ToKey(x.OrthoChartTabNum),[nameof(OrthoChartTab.TabName)]=x.TabName??"",[nameof(OrthoChartTab.IsHidden)]=x.IsHidden }).ToArray()) };
			List<OrthoChartTab> listNow=listOrthoChartTabs.ConvertAll(x => x.Copy());
			JsonObject body=ToBody(listNow);
			List<OrthoChartTab> listStored=new List<OrthoChartTab>();
			ChangedWhole.Save(apiOperation,"tabs",body,ToBody(listOrthoChartTabsOld),() => {
				listStored=funcReadStored();
				for(int i=0;i<listNow.Count;i++) {
					if(listNow[i].OrthoChartTabNum!=0) {
						continue;
					}
					//A new one that is there already: the answer to its save was lost, or somebody else made the same. The window's own has the number from now on: after a "Yes" it is that tab, and no other one.
					listNow[i].OrthoChartTabNum=listStored.Find(x => x.TabName==listNow[i].TabName && !listOrthoChartTabsOld.Exists(y => y.OrthoChartTabNum==x.OrthoChartTabNum)
						&& !listNow.Exists(y => y.OrthoChartTabNum==x.OrthoChartTabNum))?.OrthoChartTabNum??0;
					listOrthoChartTabs[i].OrthoChartTabNum=listNow[i].OrthoChartTabNum;
				}
				body[ITEMS]=ToBody(listNow)[ITEMS]!.DeepClone();
				return ToBody(listStored);
			},bodyMerged => {
				bodyMerged[nameof(ReplaceOrthoChartTabsRequest.Known)]=new JsonArray(listStored.Select(x => (JsonNode?)JsonValue.Create(x.OrthoChartTabNum)).ToArray());
				foreach(JsonObject item in GetRecords(bodyMerged,ITEMS).Where(x => x[nameof(OrthoChartTab.OrthoChartTabNum)]==null)) {
					item.Remove(nameof(OrthoChartTab.OrthoChartTabNum));//a new one is sent without a number
				}
				List<ApiOrthoChartTab> listSaved=ClinicalCalls.Save<OrthoChartTabList>(listOrthoChartTabs,apiOperation,bodyMerged).Value!.Items;
				JsonArray jsonArraySent=bodyMerged[ITEMS]!.AsArray();
				if(listSaved.Count!=jsonArraySent.Count) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,ITEMS);
				}
				//The new ones are in the same order in both lists.
				List<long> listNew=listSaved.Where((x,i) => jsonArraySent[i]![nameof(OrthoChartTab.OrthoChartTabNum)]==null).Select(x => x.OrthoChartTabNum??0).ToList();
				listNow.FindAll(x => x.OrthoChartTabNum==0).Zip(listNew).ToList().ForEach(x => x.First.OrthoChartTabNum=x.Second);
			},(name,value) => {
				listOrthoChartTabsOld.Clear();
				listOrthoChartTabsOld.AddRange(value!.AsArray().Select(x => new OrthoChartTab { OrthoChartTabNum=(long)x![nameof(OrthoChartTab.OrthoChartTabNum)]!,
					TabName=(string)x[nameof(OrthoChartTab.TabName)]!,IsHidden=(bool)x[nameof(OrthoChartTab.IsHidden)]! }));
			});
			for(int i=0;i<listOrthoChartTabs.Count;i++) {
				listOrthoChartTabs[i].OrthoChartTabNum=listNow[i].OrthoChartTabNum;
				listOrthoChartTabs[i].ItemOrder=i;
			}
		}

		///<summary>The columns and the tabs they show in, as SaveColumns compares them: each tab with its columns in order and their widths on it, the columns themselves, and those that are in no tab any
		///more and go. A column is known by its number, a new one by its description.</summary>
		public static JsonObject MakeColumns(IEnumerable<(long orthoChartTabNum,List<(DisplayField displayField,int columnWidthOverride)> listColumns)> enumerableTabs,IEnumerable<long> enumerableDeleted) {
			JsonObject jsonObject=new JsonObject();
			List<DisplayField> listDisplayFields=new List<DisplayField>();
			foreach((long orthoChartTabNum,List<(DisplayField displayField,int columnWidthOverride)> listColumns) in enumerableTabs) {
				jsonObject[TAB+ProcedureCalls.ToText(orthoChartTabNum)]=new JsonArray(listColumns.Select(x => (JsonNode?)new JsonObject { [KEY]=GetKey(x.displayField),
					[nameof(OrthoChartTabLink.ColumnWidthOverride)]=x.columnWidthOverride }).ToArray());
				listDisplayFields.AddRange(listColumns.Select(x => x.displayField).Where(x => !listDisplayFields.Exists(y => GetKey(y)==GetKey(x))));
			}
			//Always in the order of their numbers, the new ones last: the order that counts is that of each tab.
			jsonObject[nameof(SaveOrthoChartColumnsRequest.Fields)]=new JsonArray(listDisplayFields.OrderBy(x => x.DisplayFieldNum==0).ThenBy(x => x.DisplayFieldNum).Select(x => (JsonNode?)new JsonObject { [KEY]=GetKey(x),
				[nameof(DisplayField.DisplayFieldNum)]=ClinicalCalls.ToKey(x.DisplayFieldNum),[nameof(DisplayField.InternalName)]=x.InternalName??"",[nameof(DisplayField.Description)]=x.Description??"",
				[nameof(DisplayField.DescriptionOverride)]=x.DescriptionOverride??"",[nameof(DisplayField.ColumnWidth)]=x.ColumnWidth,[nameof(DisplayField.ItemOrder)]=x.ItemOrder,
				[nameof(DisplayField.PickList)]=x.PickList??"" }).ToArray());
			jsonObject[nameof(SaveOrthoChartColumnsRequest.DeletedFields)]=new JsonArray(enumerableDeleted.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			return jsonObject;
		}

		private static string GetKey(DisplayField displayField) {
			return displayField.DisplayFieldNum==0 ? "+"+displayField.Description : ProcedureCalls.ToText(displayField.DisplayFieldNum);
		}

		///<summary>The same as these lists have it.</summary>
		public static JsonObject MakeColumns(List<OrthoChartTab> listOrthoChartTabs,List<OrthoChartTabLink> listOrthoChartTabLinks,List<DisplayField> listDisplayFields) {
			return MakeColumns(listOrthoChartTabs.Select(x => (x.OrthoChartTabNum,listOrthoChartTabLinks.FindAll(y => y.OrthoChartTabNum==x.OrthoChartTabNum).OrderBy(y => y.ItemOrder)
				.Select(y => (displayField:listDisplayFields.Find(z => z.DisplayFieldNum!=0 && z.DisplayFieldNum==y.DisplayFieldNum)!,y.ColumnWidthOverride)).Where(y => y.displayField!=null).ToList())),new long[0]);
		}

		///<summary>What is stored now, read again: all tabs and their columns, also of a tab that somebody else has hidden since.</summary>
		public static JsonObject ReadColumns() {
			OrthoChartTabs.RefreshCache();
			OrthoChartTabLinks.RefreshCache();
			DisplayFields.RefreshCache();
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.OrthoChart);
			JsonObject jsonObject=MakeColumns(OrthoChartTabs.GetDeepCopy(),OrthoChartTabLinks.GetDeepCopy(),listDisplayFields);
			jsonObject[EXISTING]=new JsonArray(listDisplayFields.Select(x => (JsonNode?)JsonValue.Create(x.DisplayFieldNum)).ToArray());
			return jsonObject;
		}

		///<summary>The tabs of bodyNow that bodyShown doesn't have, with their columns: a window that shows a hidden or a new tab from now on.</summary>
		public static void AddTabs(JsonObject bodyShown,JsonObject bodyNow) {
			foreach(string name in bodyNow.Select(x => x.Key).Where(x => x.StartsWith(TAB,StringComparison.Ordinal) && !bodyShown.ContainsKey(x)).ToList()) {
				bodyShown[name]=bodyNow[name]?.DeepClone();
			}
			JsonArray jsonArrayFields=bodyShown[nameof(SaveOrthoChartColumnsRequest.Fields)]!.AsArray();
			HashSet<string> hashSetKeys=GetRecords(bodyShown,nameof(SaveOrthoChartColumnsRequest.Fields)).Select(x => (string)x[KEY]!).ToHashSet();
			GetRecords(bodyNow,nameof(SaveOrthoChartColumnsRequest.Fields)).Where(x => !hashSetKeys.Contains((string)x[KEY]!)).ToList().ForEach(x => jsonArrayFields.Add(x.DeepClone()));
		}

		private static string GetText(JsonObject record,string name) {
			return (string)record[name]!;
		}

		private static List<JsonObject> GetRecords(JsonObject body,string name) {
			return (body[name] as JsonArray)?.Select(x => x!.AsObject()).ToList()??new List<JsonObject>();
		}

		///<summary>The columns and the tabs they show in, one save. body, bodyShown: as the window has them now and as it opened (MakeColumns). funcReadStored: ReadColumns. A column that somebody else put on
		///a tab, took off or changed meanwhile stays so. saved: the window.</summary>
		public static void SaveColumns(object saved,JsonObject body,JsonObject bodyShown,Func<JsonObject> funcReadStored) {
			const string FIELDS=nameof(SaveOrthoChartColumnsRequest.Fields);
			const string DELETED=nameof(SaveOrthoChartColumnsRequest.DeletedFields);
			JsonObject stored=new JsonObject();
			//A tab that was hidden since through this window is none of its save: its columns stay as they are.
			bodyShown.Select(x => x.Key).Where(x => x.StartsWith(TAB,StringComparison.Ordinal) && !body.ContainsKey(x)).ToList().ForEach(x => bodyShown.Remove(x));
			HashSet<string> hashSetShown=bodyShown.Select(x => x.Key).Where(x => x.StartsWith(TAB,StringComparison.Ordinal)).SelectMany(x => GetRecords(bodyShown,x)).Select(x => GetText(x,KEY)).ToHashSet();
			bodyShown[FIELDS]=new JsonArray(GetRecords(bodyShown,FIELDS).Where(x => hashSetShown.Contains(GetText(x,KEY))).Select(x => (JsonNode?)x.DeepClone()).ToArray());//nor are the columns that only it has
			ChangedWhole.Save(ApiOperations.SaveOrthoChartColumns,"columns",body,bodyShown,() => {
				stored=funcReadStored();
				TakeNumbers(body,stored);
				return stored;
			},merged => {
				List<JsonObject> listFields=GetRecords(merged,FIELDS);
				List<string> listTabs=merged.Select(x => x.Key).Where(x => x.StartsWith(TAB,StringComparison.Ordinal) && merged[x]!=null).ToList();
				HashSet<long> hashSetExisting=((JsonArray?)stored[EXISTING]??new JsonArray()).Select(x => (long)x!).ToHashSet();
				//A column on a tab, that is among the columns no more: somebody else put it there while it was taken off its last tab here, or deleted it while it was put on a tab here.
				foreach(string key in listTabs.SelectMany(x => GetRecords(merged,x)).Select(x => (string)x[KEY]!).Distinct().Where(x => !listFields.Exists(y => GetText(y,KEY)==x)).ToList()) {
					JsonObject? field=GetRecords(stored,FIELDS).Concat(GetRecords(body,FIELDS)).FirstOrDefault(x => GetText(x,KEY)==key);
					if(field!=null) {
						listFields.Add(field);
					}
				}
				HashSet<string> hashSetOnTabs=listTabs.SelectMany(x => GetRecords(merged,x)).Select(x => GetText(x,KEY)).ToHashSet();
				listFields.RemoveAll(x => !hashSetOnTabs.Contains(GetText(x,KEY)));//on a tab that is not sent: it stays as it is stored
				HashSet<string> hashSetKept=listFields.Select(x => (string)x[KEY]!)
					.Concat(stored.Select(x => x.Key).Where(x => x.StartsWith(TAB,StringComparison.Ordinal) && !listTabs.Contains(x)).SelectMany(x => GetRecords(stored,x)).Select(x => (string)x[KEY]!)).ToHashSet();
				ClinicalCalls.Save<SaveOrthoChartColumnsResponse>(saved,ApiOperations.SaveOrthoChartColumns,new SaveOrthoChartColumnsRequest {
					Fields=listFields.Select(x => new SaveOrthoChartColumnsRequestFieldsItem {
						DisplayFieldNum=x[nameof(DisplayField.DisplayFieldNum)] is JsonNode jsonNode && hashSetExisting.Contains((long)jsonNode) ? (long)jsonNode : (long?)null,//one that was deleted is made again
						InternalName=(string)x[nameof(DisplayField.InternalName)]!,Description=(string)x[nameof(DisplayField.Description)]!,DescriptionOverride=(string)x[nameof(DisplayField.DescriptionOverride)]!,
						ColumnWidth=(int)x[nameof(DisplayField.ColumnWidth)]!,ItemOrder=(int)x[nameof(DisplayField.ItemOrder)]!,PickList=(string)x[nameof(DisplayField.PickList)]! }).ToList(),
					DeletedFields=(merged[DELETED] as JsonArray??new JsonArray()).Select(x => (long)x!).Where(x => hashSetExisting.Contains(x) && !hashSetKept.Contains(ProcedureCalls.ToText(x))).ToList(),
					Tabs=listTabs.Select(x => new SaveOrthoChartColumnsRequestTabsItem { OrthoChartTabNum=long.Parse(x.Substring(TAB.Length),CultureInfo.InvariantCulture),
						Columns=GetRecords(merged,x).Select(y => (field:listFields.Find(z => GetText(z,KEY)==GetText(y,KEY)),column:y)).Where(y => y.field!=null)
							.Select(y => new SaveOrthoChartColumnsRequestTabsItemColumnsItem { Description=(string)y.field![nameof(DisplayField.Description)]!,
								ColumnWidthOverride=(int)y.column[nameof(OrthoChartTabLink.ColumnWidthOverride)]! }).ToList() }).ToList() });
			});
		}

		///<summary>A new column whose description is stored already gets its number: the answer to its save was lost, or somebody else made the same.</summary>
		private static void TakeNumbers(JsonObject body,JsonObject stored) {
			const string FIELDS=nameof(SaveOrthoChartColumnsRequest.Fields);
			foreach(JsonObject field in GetRecords(body,FIELDS).Where(x => x[nameof(DisplayField.DisplayFieldNum)]==null)) {
				JsonObject? fieldStored=GetRecords(stored,FIELDS).Find(x => GetText(x,nameof(DisplayField.Description))==GetText(field,nameof(DisplayField.Description)));
				if(fieldStored==null || GetRecords(body,FIELDS).Exists(x => GetText(x,KEY)==GetText(fieldStored,KEY))) {//or somebody else gave this name to a column that is here under its old one: the API says that the name is there
					continue;
				}
				string key=(string)field[KEY]!;
				foreach(JsonObject column in body.Select(x => x.Key).Where(x => x.StartsWith(TAB,StringComparison.Ordinal)).SelectMany(x => GetRecords(body,x)).Where(x => GetText(x,KEY)==key)) {
					column[KEY]=(string)fieldStored[KEY]!;
				}
				foreach(string name in new[] { KEY,nameof(DisplayField.DisplayFieldNum),nameof(DisplayField.ItemOrder) }) {
					field[name]=fieldStored[name]?.DeepClone();
				}
			}
		}
		#endregion Tabs and columns

		#region Hardware
		///<summary>Charts these kinds on these teeth (1 to 32 or A to T, in the order of the mouth) for today: a bracket on each, a wire for the upper and one for the lower ones,
		///an elastic over all.</summary>
		public static void AddHardware(long patNum,List<long> listOrthoHardwareSpecNums,List<string> listTeeth) {
			Add(new AddOrthoHardwaresRequest { PatNum=patNum,OrthoHardwareSpecNums=listOrthoHardwareSpecNums,Teeth=listTeeth });
		}

		///<summary>Charts what these prescriptions name on their own teeth, for today. Returns what to tell the user of each that has a tooth which is none, "" for nothing: the API stops at such a tooth, as the
		///program does, and says nothing.</summary>
		public static string AddHardwareOfRxs(long patNum,List<OrthoRx> listOrthoRxs,Func<long,OrthoHardwareSpec?> funcGetSpec) {
			Add(new AddOrthoHardwaresRequest { PatNum=patNum,OrthoRxNums=listOrthoRxs.Select(x => x.OrthoRxNum).ToList() });
			List<string> listTexts=new List<string>();
			foreach(OrthoRx orthoRx in listOrthoRxs) {
				OrthoHardwareSpec? orthoHardwareSpec=funcGetSpec(orthoRx.OrthoHardwareSpecNum);
				if(orthoHardwareSpec==null) {
					continue;
				}
				OrthoHardwares.MakeFromRx(patNum,orthoRx,orthoHardwareSpec,out string textInvalid);
				if(textInvalid!="") {
					listTexts.Add(textInvalid);
				}
			}
			return string.Join("\r\n\r\n",listTexts);
		}

		///<summary>Charts these items of the patient again, for today.</summary>
		public static void CopyHardware(long patNum,List<OrthoHardware> listOrthoHardwares) {
			Add(new AddOrthoHardwaresRequest { PatNum=patNum,CopyFrom=listOrthoHardwares.Select(x => x.OrthoHardwareNum).ToList() });
		}

		private static void Add(AddOrthoHardwaresRequest addOrthoHardwaresRequest) {
			ClinicalCalls.Save<JsonObject>(new object(),ApiOperations.AddOrthoHardwares,addOrthoHardwaresRequest);
		}

		public static void SetHardwareHidden(List<OrthoHardware> listOrthoHardwares,bool isHidden) {
			ClinicalCalls.Save<JsonObject>(new object(),ApiOperations.SetOrthoHardwaresHidden,new SetOrthoHardwaresHiddenRequest {
				OrthoHardwareNums=listOrthoHardwares.Select(x => x.OrthoHardwareNum).ToList(),IsHidden=isHidden });
		}

		public static void DeleteHardware(List<OrthoHardware> listOrthoHardwares) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteOrthoHardwares,new DeleteOrthoHardwaresRequest {
				OrthoHardwareNums=listOrthoHardwares.Select(x => x.OrthoHardwareNum).ToList() });
		}

		///<summary>All kinds of one type in the order they are to have.</summary>
		public static void SaveOrder(List<OrthoHardwareSpec> listOrthoHardwareSpecs) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.ReorderOrthoHardwareSpecs,new ReorderOrthoHardwareSpecsRequest {
				OrthoHardwareSpecNums=listOrthoHardwareSpecs.Select(x => x.OrthoHardwareSpecNum).ToList() });
		}

		///<summary>All prescriptions in the order they are to have.</summary>
		public static void SaveOrder(List<OrthoRx> listOrthoRxs) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.ReorderOrthoRxs,new ReorderOrthoRxsRequest { OrthoRxNums=listOrthoRxs.Select(x => x.OrthoRxNum).ToList() });
		}
		#endregion Hardware
	}
}
