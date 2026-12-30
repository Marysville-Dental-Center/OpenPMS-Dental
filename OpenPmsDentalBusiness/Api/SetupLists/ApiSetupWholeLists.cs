// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, section 6.4): the setup lists that are replaced whole, each in one call with the ETag of the list as it was
// read: quick paste notes, field links, the display fields of a category, the reports menu, a group of graphic reports, and required fields with their
// conditions. A list another computer changed since the window loaded it is refused, and nothing is sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ApiSetupWholeLists {
		private const string WHAT_LIST="list";

		#region Quick paste
		public const string ReasonAbbreviationInUse="abbreviation_in_use";

		///<summary>Saves the categories, in their order, with their notes, in theirs. A category added in the window has a negative key, which its notes carry.
		///A note of no category in the list (an old one with none) is neither read nor changed. Returns whether anything was saved.</summary>
		public static bool SaveQuickPaste(List<QuickPasteCat> listCatsNew,List<QuickPasteCat> listCatsOld,List<QuickPasteNote> listNotesNew,List<QuickPasteNote> listNotesOld) {
			QuickPasteWholeListUpdate quickPasteWholeListUpdate=new QuickPasteWholeListUpdate {
				Items=listCatsNew.Select(x => new QuickPasteWholeListUpdateItemsItem {
					QuickPasteCatNum=x.QuickPasteCatNum>0 ? x.QuickPasteCatNum : (long?)null,
					Description=x.Description??"",
					DefaultForTypes=x.DefaultForTypes??"",
					Notes=listNotesNew.Where(y => y.QuickPasteCatNum==x.QuickPasteCatNum).Select(y => new QuickPasteWholeListUpdateItemsItemNotesItem {
						QuickPasteNoteNum=y.QuickPasteNoteNum>0 ? y.QuickPasteNoteNum : (long?)null,Note=y.Note??"",Abbreviation=y.Abbreviation??"" }).ToList(),
				}).ToList(),
			};
			string signature=SetupListCalls.ToText(quickPasteWholeListUpdate);
			string loaded=GetQuickPasteText(listCatsOld,listNotesOld.Where(x => listCatsOld.Any(y => y.QuickPasteCatNum==x.QuickPasteCatNum)));
			return SetupListCalls.Save(new SetupListSave<QuickPasteWholeList>(listCatsNew,signature,WHAT_LIST,ApiOperations.SetQuickPasteNotes,
				x => quickPasteWholeListUpdate)
			{
				OperationRead=ApiOperations.GetAllQuickPasteNotes,
				FuncIsAsWanted=x => signature==SetupListCalls.ToText(new QuickPasteWholeListUpdate {
					Items=x.Items.Select(y => new QuickPasteWholeListUpdateItemsItem {
						QuickPasteCatNum=y.QuickPasteCatNum,Description=y.Description??"",DefaultForTypes=y.DefaultForTypes??"",
						Notes=y.Notes.Select(z => new QuickPasteWholeListUpdateItemsItemNotesItem { QuickPasteNoteNum=z.QuickPasteNoteNum,Note=z.Note??"",
							Abbreviation=z.Abbreviation??"" }).ToList(),
					}).ToList() }),
				FuncIsAsLoaded=x => loaded==GetQuickPasteText(
					x.Items.Select(y => new QuickPasteCat { QuickPasteCatNum=y.QuickPasteCatNum??0,ItemOrder=y.ItemOrder??0,Description=y.Description,
						DefaultForTypes=y.DefaultForTypes }),
					x.Items.SelectMany(y => y.Notes.Select(z => new QuickPasteNote { QuickPasteNoteNum=z.QuickPasteNoteNum??0,QuickPasteCatNum=y.QuickPasteCatNum??0,
						ItemOrder=z.ItemOrder??0,Note=z.Note,Abbreviation=z.Abbreviation }))),
				//Edit Quick Paste Note asked when the abbreviation was entered.
				FuncConfirm=x => x==ReasonAbbreviationInUse,
			})!=null;
		}

		///<summary>Every column of both lists by key: the places too, whatever the order rows with the same place were read in.</summary>
		private static string GetQuickPasteText(IEnumerable<QuickPasteCat> enumerableCats,IEnumerable<QuickPasteNote> enumerableNotes) {
			return JoinRows(enumerableCats.OrderBy(x => x.QuickPasteCatNum).Select(x => new object?[] { x.QuickPasteCatNum,x.ItemOrder,x.Description,x.DefaultForTypes }))
				+"|"+JoinRows(enumerableNotes.OrderBy(x => x.QuickPasteNoteNum).Select(x => new object?[] { x.QuickPasteNoteNum,x.QuickPasteCatNum,x.ItemOrder,x.Note,
					x.Abbreviation }));
		}
		#endregion Quick paste

		#region Field links
		///<summary>Saves where the patient and appointment fields are hidden. The new keys are put into listNew's rows. Returns whether anything was saved.
		///</summary>
		public static bool SaveFieldDefLinks(List<FieldDefLink> listNew,List<FieldDefLink> listOld) {
			FieldDefLinkWholeListUpdate fieldDefLinkWholeListUpdate=new FieldDefLinkWholeListUpdate {
				Items=listNew.Select(x => new FieldDefLinkListItem { FieldDefLinkNum=SetupListCalls.ToKey(x.FieldDefLinkNum),
					FieldDefNum=SetupListCalls.ToKey(x.FieldDefNum),FieldDefType=x.FieldDefType.ToString(),FieldLocation=x.FieldLocation.ToString() }).ToList(),
			};
			ApiResponse<FieldDefLinkWholeList>? apiResponse=SetupListCalls.Save(new SetupListSave<FieldDefLinkWholeList>(listNew,
				SetupListCalls.ToText(fieldDefLinkWholeListUpdate),WHAT_LIST,ApiOperations.ReplaceFieldDefLinks,x => fieldDefLinkWholeListUpdate)
			{
				OperationRead=ApiOperations.GetAllFieldDefLinks,
				FuncIsAsWanted=x => GetFieldDefLinksText(x)==GetFieldDefLinksText(listNew),
				FuncIsAsLoaded=x => GetFieldDefLinksText(x)==GetFieldDefLinksText(listOld),
			});
			if(apiResponse==null) {
				return false;
			}
			for(int i=0;i<listNew.Count && i<apiResponse.Value!.Items.Count;i++) {//the list as stored, in the order sent
				listNew[i].FieldDefLinkNum=apiResponse.Value.Items[i].FieldDefLinkNum??0;
			}
			return true;
		}

		private static string GetFieldDefLinksText(List<FieldDefLink> listFieldDefLinks) {
			return JoinRows(listFieldDefLinks.OrderBy(x => x.FieldDefLinkNum).Select(x => new object?[] { x.FieldDefLinkNum,x.FieldDefNum,x.FieldDefType,x.FieldLocation }));
		}

		private static string GetFieldDefLinksText(FieldDefLinkWholeList fieldDefLinkWholeList) {
			return JoinRows(fieldDefLinkWholeList.Items.OrderBy(x => x.FieldDefLinkNum)
				.Select(x => new object?[] { x.FieldDefLinkNum??0,x.FieldDefNum??0,x.FieldDefType,x.FieldLocation }));
		}
		#endregion Field links

		#region Display fields of a category
		///<summary>The category shows these columns, in their order, or its default ones (isDefault). listOld are the columns the window loaded, which have no
		///key when the category showed its default ones.</summary>
		public static void SaveDisplayFields(DisplayFieldCategory displayFieldCategory,List<DisplayField> listNew,bool isDefault,List<DisplayField> listOld) {
			DisplayFieldWholeListUpdate displayFieldWholeListUpdate=new DisplayFieldWholeListUpdate {
				IsDefault=isDefault,
				Items=isDefault ? new List<DisplayFieldWholeListUpdateItemsItem>() : listNew.Select(x => new DisplayFieldWholeListUpdateItemsItem {
					InternalName=x.InternalName??"",Description=x.Description??"",ColumnWidth=x.ColumnWidth,PickList=x.PickList??"",
					DescriptionOverride=x.DescriptionOverride??"" }).ToList(),
			};
			List<DisplayField> listStored=listOld.Any(x => x.DisplayFieldNum==0) ? new List<DisplayField>() : listOld;
			SetupListCalls.Save(new SetupListSave<DisplayFieldWholeList>(listNew,SetupListCalls.ToText(displayFieldWholeListUpdate),WHAT_LIST,
				ApiOperations.SetDisplayFields,x => displayFieldWholeListUpdate)
			{
				OperationRead=ApiOperations.GetDisplayFieldsOfCategory,
				PathTexts=new Dictionary<string,string> { { "Category",displayFieldCategory.ToString() } },
				FuncIsAsWanted=x => isDefault && x.Items.Count==0,//else the rows are written anew, as the program writes them
				FuncIsAsLoaded=x => JoinRows(x.Items.Select(y => new object?[] { y.DisplayFieldNum??0,y.InternalName,y.Description,y.ColumnWidth??0,y.PickList,
					y.DescriptionOverride }).ToList()) == JoinRows(listStored.Select(y => new object?[] { y.DisplayFieldNum,y.InternalName,y.Description,y.ColumnWidth,y.PickList,
					y.DescriptionOverride }).ToList()),
			});
		}
		#endregion Display fields of a category

		#region The reports menu
		///<summary>Saves the name, place, hidden and submenu of the reports that differ from listOld, as the window loaded them. No report is added or removed.
		///Returns whether anything was saved.</summary>
		public static bool SaveDisplayReports(List<DisplayReport> listNew,List<DisplayReport> listOld) {
			SetDisplayReportsRequest setDisplayReportsRequest=new SetDisplayReportsRequest();
			foreach(DisplayReport displayReport in listNew) {
				DisplayReport? displayReportOld=listOld.Find(x => x.DisplayReportNum==displayReport.DisplayReportNum);
				if(displayReportOld==null) {
					throw new ArgumentException("DisplayReport: the OpenPMS API adds no report.",nameof(listNew));
				}
				if(GetReportText(displayReport)!=GetReportText(displayReportOld)) {
					setDisplayReportsRequest.Items.Add(new SetDisplayReportsRequestItemsItem { DisplayReportNum=displayReport.DisplayReportNum,
						Description=displayReport.Description??"",ItemOrder=displayReport.ItemOrder,IsHidden=displayReport.IsHidden,
						IsVisibleInSubMenu=displayReport.IsVisibleInSubMenu });
				}
			}
			if(setDisplayReportsRequest.Items.Count==0) {
				return false;
			}
			return SetupListCalls.Save(new SetupListSave<DisplayReportWholeList>(listNew,SetupListCalls.ToText(setDisplayReportsRequest),WHAT_LIST,
				ApiOperations.SetDisplayReports,x => setDisplayReportsRequest)
			{
				OperationRead=ApiOperations.GetAllDisplayReports,
				FuncIsAsWanted=x => listNew.All(y => x.Items.Any(z => GetReportText(z)==GetReportText(y))),
				FuncIsAsLoaded=x => listOld.All(y => x.Items.Any(z => GetReportText(z)==GetReportText(y))),
			})!=null;
		}

		private static string GetReportText(DisplayReport displayReport) {
			return JoinRow(displayReport.DisplayReportNum,displayReport.Description,displayReport.ItemOrder,displayReport.IsHidden,displayReport.IsVisibleInSubMenu);
		}

		private static string GetReportText(ApiDisplayReport apiDisplayReport) {
			return JoinRow(apiDisplayReport.DisplayReportNum??0,apiDisplayReport.Description,apiDisplayReport.ItemOrder??0,apiDisplayReport.IsHidden??false,
				apiDisplayReport.IsVisibleInSubMenu??false);
		}
		#endregion The reports menu

		#region Graphic reports
		///<summary>The tabs of a group with their cells, both by their numbers, as the program's own question has them.</summary>
		public static List<DashboardLayout> GetDashboardGroup(string dashboardGroupName) {
			DashboardGroup dashboardGroup=SetupListCalls.Send<DashboardGroup>(new ApiCall(ApiOperations.GetDashboardGroup) {
				PathTexts=new Dictionary<string,string> { { "DashboardGroupName",dashboardGroupName } } }).Value!;
			return dashboardGroup.Items.OrderBy(x => x.DashboardLayoutNum).Select(x => new DashboardLayout {
				DashboardLayoutNum=x.DashboardLayoutNum??0,
				UserNum=x.UserNum??0,
				UserGroupNum=x.UserGroupNum??0,
				DashboardTabName=x.DashboardTabName??"",
				DashboardTabOrder=x.DashboardTabOrder??0,
				DashboardRows=x.DashboardRows??0,
				DashboardColumns=x.DashboardColumns??0,
				DashboardGroupName=x.DashboardGroupName??"",
				Cells=x.Cells.OrderBy(y => y.DashboardCellNum).Select(y => new DashboardCell {
					DashboardCellNum=y.DashboardCellNum??0,
					DashboardLayoutNum=x.DashboardLayoutNum??0,
					CellRow=y.CellRow??0,
					CellColumn=y.CellColumn??0,
					CellType=Enum.TryParse(y.CellType,out DashboardCellType dashboardCellType) ? dashboardCellType : DashboardCellType.NotDefined,
					CellSettings=y.CellSettings??"",
					LastQueryTime=PracticeClock.FromApi(y.LastQueryTime),
					LastQueryData=y.LastQueryData??"",
					RefreshRateSeconds=y.RefreshRateSeconds??0,
				}).ToList(),
			}).ToList();
		}

		///<summary>The group becomes these tabs with their cells, which all get new keys. listOld is the group as the window loaded it.</summary>
		public static void SaveDashboardGroup(string dashboardGroupName,List<DashboardLayout> listNew,List<DashboardLayout> listOld) {
			DashboardGroupUpdate dashboardGroupUpdate=new DashboardGroupUpdate {
				Items=listNew.Select(x => new DashboardGroupUpdateItemsItem {
					UserNum=SetupListCalls.ToKey(x.UserNum),
					UserGroupNum=SetupListCalls.ToKey(x.UserGroupNum),
					DashboardTabName=x.DashboardTabName??"",
					DashboardTabOrder=x.DashboardTabOrder,
					DashboardRows=x.DashboardRows,
					DashboardColumns=x.DashboardColumns,
					Cells=x.Cells.Select(y => new DashboardGroupUpdateItemsItemCellsItem {
						CellRow=y.CellRow,
						CellColumn=y.CellColumn,
						CellType=y.CellType.ToString(),
						CellSettings=y.CellSettings??"",
						LastQueryTime=PracticeClock.ToApi(y.LastQueryTime.AddTicks(-(y.LastQueryTime.Ticks%TimeSpan.TicksPerSecond))),
						LastQueryData=y.LastQueryData??"",
						RefreshRateSeconds=y.RefreshRateSeconds,
					}).ToList(),
				}).ToList(),
			};
			string signature=SetupListCalls.ToText(dashboardGroupUpdate);
			SetupListCalls.Save(new SetupListSave<DashboardGroup>(listNew,signature,"group",ApiOperations.SetDashboardGroup,x => dashboardGroupUpdate) {
				OperationRead=ApiOperations.GetDashboardGroup,
				PathTexts=new Dictionary<string,string> { { "DashboardGroupName",dashboardGroupName } },
				//Every save gives new keys, so the keys and the columns that can be edited say whether it was saved since.
				FuncIsAsLoaded=x => JoinRows(x.Items.OrderBy(y => y.DashboardLayoutNum).Select(y => new object?[] { y.DashboardLayoutNum??0,y.DashboardTabName,
						y.DashboardTabOrder??0,y.DashboardRows??0,y.DashboardColumns??0 }))
					+"|"+JoinRows(x.Items.SelectMany(y => y.Cells).OrderBy(y => y.DashboardCellNum).Select(y => new object?[] { y.DashboardCellNum??0,y.CellRow??0,
						y.CellColumn??0,y.CellType,y.CellSettings }))
					==JoinRows(listOld.OrderBy(y => y.DashboardLayoutNum).Select(y => new object?[] { y.DashboardLayoutNum,y.DashboardTabName,y.DashboardTabOrder,
						y.DashboardRows,y.DashboardColumns }))
					+"|"+JoinRows(listOld.SelectMany(y => y.Cells).OrderBy(y => y.DashboardCellNum).Select(y => new object?[] { y.DashboardCellNum,y.CellRow,y.CellColumn,
						y.CellType,y.CellSettings })),
			});
		}
		#endregion Graphic reports

		#region Required fields
		///<summary>One row for each name that is not required yet in that part of the program.</summary>
		public static void AddRequiredFields(RequiredFieldType requiredFieldType,List<RequiredFieldName> listRequiredFieldNames) {
			SetupListCalls.Send<AddRequiredFieldsResponse>(new ApiCall(ApiOperations.AddRequiredFields) { Body=new AddRequiredFieldsRequest {
				FieldType=requiredFieldType.ToString(),FieldNames=listRequiredFieldNames.Select(x => x.ToString()).ToList() } });
		}

		///<summary>With their conditions.</summary>
		public static void RemoveRequiredFields(List<long> listRequiredFieldNums) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.RemoveRequiredFields) { Body=new RemoveRequiredFieldsRequest {
				RequiredFieldNums=listRequiredFieldNums } });
		}

		///<summary>The conditions of one type become listNew. listOld are the rows of that type the window loaded. When isAdded, listNew comes beside the
		///conditions of the type that are there (the window changed another type's condition into this one).</summary>
		public static void SetConditions(long requiredFieldNum,RequiredFieldName conditionType,List<RequiredFieldCondition> listNew,List<RequiredFieldCondition> listOld,
			bool isAdded=false)
		{
			SetRequiredFieldConditionsRequest setRequiredFieldConditionsRequest=new SetRequiredFieldConditionsRequest { Items=listNew.Select(ToItem).ToList() };
			//The read and the save answer with the same rows by two names, so both are read as the first.
			List<ApiRequiredFieldCondition> GetItems(JsonObject jsonObject) => jsonObject.Deserialize<GetRequiredFieldConditionsResponse>(ApiJson.Options)!.Items;
			SetupListCalls.Save(new SetupListSave<JsonObject>(listNew,
				requiredFieldNum.ToString(CultureInfo.InvariantCulture)+" "+conditionType+SetupListCalls.ToText(setRequiredFieldConditionsRequest),"condition",
				ApiOperations.SetRequiredFieldConditions,conditions => {
					if(isAdded) {
						setRequiredFieldConditionsRequest.Items.InsertRange(0,GetItems(conditions!).Select(x => new SetRequiredFieldConditionsRequestItemsItem {
							Operator=x.Operator??"",ConditionValue=x.ConditionValue??"",ConditionRelationship=x.ConditionRelationship }));
					}
					return setRequiredFieldConditionsRequest;
				})
			{
				OperationRead=ApiOperations.GetRequiredFieldConditions,
				PathValues=SetupListCalls.Path("RequiredFieldNum",requiredFieldNum),
				PathTexts=new Dictionary<string,string> { { "ConditionType",conditionType.ToString() } },
				FuncIsAsLoaded=x => isAdded || JoinRows(GetItems(x).OrderBy(y => y.RequiredFieldConditionNum).Select(y => new object?[] { y.RequiredFieldConditionNum??0,y.Operator,
						y.ConditionValue,y.ConditionRelationship }))
					==JoinRows(listOld.OrderBy(y => y.RequiredFieldConditionNum).Select(y => new object?[] { y.RequiredFieldConditionNum,y.Operator,y.ConditionValue,
						y.ConditionRelationship })),
			});
		}

		private static SetRequiredFieldConditionsRequestItemsItem ToItem(RequiredFieldCondition requiredFieldCondition) {
			return new SetRequiredFieldConditionsRequestItemsItem { Operator=requiredFieldCondition.Operator.ToString(),
				ConditionValue=requiredFieldCondition.ConditionValue??"",ConditionRelationship=requiredFieldCondition.ConditionRelationship.ToString() };
		}
		#endregion Required fields

		#region Comparing
		///<summary>A row as text for comparing two: null text is empty, an enum is its name.</summary>
		private static string JoinRow(params object?[] arrayValues) {
			return System.Text.Json.JsonSerializer.Serialize(arrayValues.Select(x => Convert.ToString(x,CultureInfo.InvariantCulture)??""));
		}

		private static string JoinRows(IEnumerable<object?[]> enumerableRows) {
			return string.Join("\n",enumerableRows.Select(x => JoinRow(x)));
		}
		#endregion Comparing
	}
}
