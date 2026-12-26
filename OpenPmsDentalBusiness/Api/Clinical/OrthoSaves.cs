// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.8 and 4.6): the orthodontic chart through the OpenPMS API: today's row, what changed on the chart in one save, the
// tabs and columns, the hardware charted, and the order of its kinds and prescriptions.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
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
			//The signature and the provider are the row's own, not cells.
			HashSet<string> hashSetColumns=new HashSet<string>(listDisplayFields.Where(x => x.InternalName!="Signature" && x.InternalName!="Provider").Select(x => x.Description),
				StringComparer.Ordinal);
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
		///<summary>The tabs as a whole. listOrthoChartTabsOld: as the window loaded them. New ones get their number, and each its place.</summary>
		public static void SaveTabs(List<OrthoChartTab> listOrthoChartTabs,List<OrthoChartTab> listOrthoChartTabsOld) {
			ApiOperation apiOperation=ApiOperations.ReplaceOrthoChartTabs;
			OrthoChartTabList orthoChartTabList=ClinicalCalls.Save<OrthoChartTabList>(listOrthoChartTabs,apiOperation,new ReplaceOrthoChartTabsRequest {
				Known=listOrthoChartTabsOld.Select(x => x.OrthoChartTabNum).ToList(),
				Items=listOrthoChartTabs.Select(x => new ReplaceOrthoChartTabsRequestItemsItem { OrthoChartTabNum=ClinicalCalls.ToKey(x.OrthoChartTabNum),TabName=x.TabName??"",
					IsHidden=x.IsHidden }).ToList() }).Value!;
			if(orthoChartTabList.Items.Count!=listOrthoChartTabs.Count) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(orthoChartTabList.Items));
			}
			for(int i=0;i<listOrthoChartTabs.Count;i++) {
				listOrthoChartTabs[i].OrthoChartTabNum=orthoChartTabList.Items[i].OrthoChartTabNum??0;
				listOrthoChartTabs[i].ItemOrder=i;
			}
		}

		///<summary>The columns and the tabs they show in. listDisplayFields: every column a tab shows; listDeleted: those in none. listTabs: each tab with its columns in order and
		///their widths on it. saved: the window.</summary>
		public static void SaveColumns(object saved,List<DisplayField> listDisplayFields,List<long> listDeleted,
			List<(long orthoChartTabNum,List<(string description,int columnWidthOverride)> listColumns)> listTabs)
		{
			ClinicalCalls.Save<SaveOrthoChartColumnsResponse>(saved,ApiOperations.SaveOrthoChartColumns,new SaveOrthoChartColumnsRequest {
				Fields=listDisplayFields.Select(x => new SaveOrthoChartColumnsRequestFieldsItem { DisplayFieldNum=ClinicalCalls.ToKey(x.DisplayFieldNum),InternalName=x.InternalName??"",
					Description=x.Description??"",DescriptionOverride=x.DescriptionOverride??"",ColumnWidth=x.ColumnWidth,ItemOrder=x.ItemOrder,PickList=x.PickList??"" }).ToList(),
				DeletedFields=listDeleted,
				Tabs=listTabs.Select(x => new SaveOrthoChartColumnsRequestTabsItem { OrthoChartTabNum=x.orthoChartTabNum,
					Columns=x.listColumns.Select(y => new SaveOrthoChartColumnsRequestTabsItemColumnsItem { Description=y.description,ColumnWidthOverride=y.columnWidthOverride }).ToList() })
					.ToList() });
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
