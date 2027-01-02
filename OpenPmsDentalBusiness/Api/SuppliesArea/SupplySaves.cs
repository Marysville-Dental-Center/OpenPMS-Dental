// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.10 to 4.13): supplies, their orders and their stock through the OpenPMS API. Every quantity is its ledger's: the
// API writes the rows, the sums and the log lines, each save whole or finished by the same request.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SuppliesArea {
	///<summary>The area's calls. Each throws ApiException.</summary>
	public static class SupplyCalls {
		public static AreaCalls Area { get; }=new AreaCalls(ApiArea.Supplies,"supplies, their orders and their stock are");

		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return Area.IsRouted();
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API.</summary>
		public static bool IsOn() {
			return Area.IsOn();
		}

		public static void CheckDirect(string method) {
			Area.CheckDirect(method);
		}
	}

	public static class SupplyOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/supplies";
		public const string FeatureSuppliesArea="SuppliesArea";

		///<summary>A supply is made by saveSupply, an order's item by addSupplyOrderItems (their creates are not served).</summary>
		public static IReadOnlyList<string> OperationIds { get; }=new[] { ApiOperations.SaveSupply,ApiOperations.GetSupplyStock,ApiRowTables.Get<Supply>().Get!,ApiRowTables.Get<Supply>().Update!,
			ApiRowTables.Get<Supply>().Delete!,ApiOperations.MoveSupplies,ApiOperations.SetSupplyOnHand,ApiOperations.AdjustSupplyStock,ApiOperations.ReceiveSupplies,
			ApiOperations.RepairSupplyStock,ApiOperations.ConfirmSupplyMaterials,ApiOperations.ReplaceSupplyProcCodes,ApiOperations.CreateSupplyOrders,ApiOperations.AddSupplyOrderItems,
			ApiRowTables.Get<SupplyOrderItem>().Get!,ApiRowTables.Get<SupplyOrderItem>().Update!,ApiRowTables.Get<SupplyOrderItem>().Delete!,ApiOperations.SaveSupplyCountLine,
			ApiOperations.GetSupplyCountLine,ApiOperations.DeleteSupplyCountLine,ApiOperations.PostSupplyCount,ApiOperations.ResumeSupplyCount,ApiOperations.DiscardSupplyCount,ApiOperations.ShowSupplierPassword,
			ApiOperations.RunSuppliesMaintenanceCheck }
			.Concat(new[] { typeof(Supplier),typeof(SupplyNeeded),typeof(SupplyOrder),typeof(SupplyLot) }.SelectMany(x => ApiRowTables.Get(x).GetOperations()))
			.Select(x => x.OperationId).Distinct().ToArray();
	}

	public static class SupplySaves {
		///<summary>A repair reads every ledger row, and a long order is many items.</summary>
		private static readonly TimeSpan _timeoutLong=TimeSpan.FromMinutes(5);

		#region Supplies and suppliers
		///<summary>Edit Supply's Save: the supply with its stock, its tracking settings and its place in one save. supplyOld: as the window loaded it, null for a new one.
		///levelOnHand: what was typed, for a new supply its opening stock; null to leave the stock alone. supplyNumBefore: the supply a new one comes before, 0 for last. supply
		///then has its key. supplySettingOld: the settings as the window loaded them. Only those that were changed here are sent, and one that somebody else changed since to something else refuses the
		///save: the ETag is the supply's alone.</summary>
		public static void Save(Supply supply,Supply? supplyOld,float? levelOnHand,SupplySetting supplySetting,SupplySetting? supplySettingOld,long supplyNumBefore) {
			ApiRowTable apiRowTable=ApiRowTables.Get<Supply>();
			bool isNew=supplyOld==null;
			(JsonObject body,JsonObject settings,JsonObject? settingsOld) MakeBody() {
				//The API keeps the places, also of one that is hidden or shown again; a supply never changes its supplier.
				JsonObject jsonObjectBody=ToBody(apiRowTable,supply,supplyOld,isNew ? ApiRowUse.Create : ApiRowUse.Update,nameof(Supply.ItemOrder));
				JsonObject jsonObjectSettings=ToSettings(supplySetting);
				JsonObject? jsonObjectSettingsOld=isNew || supplySettingOld==null ? null : ToSettings(supplySettingOld);
				if(jsonObjectSettingsOld!=null) {
					foreach(string name in jsonObjectSettingsOld.Select(x => x.Key).Where(x => ChangedFields.IsSame(jsonObjectSettings[x],jsonObjectSettingsOld[x])).ToList()) {
						jsonObjectSettings.Remove(name);
					}
				}
				if(jsonObjectSettings.Count>0) {
					jsonObjectBody["Settings"]=jsonObjectSettings.DeepClone();
				}
				if(levelOnHand!=null) {
					jsonObjectBody["LevelOnHand"]=ToQty(levelOnHand.Value);
				}
				if(isNew) {
					jsonObjectBody["InsertBefore"]=SetupListCalls.ToKey(supplyNumBefore);
				}
				else {
					jsonObjectBody["SupplyNum"]=supply.SupplyNum;
				}
				return (jsonObjectBody,jsonObjectSettings,jsonObjectSettingsOld);
			}
			(JsonObject body,JsonObject settings,JsonObject? settingsOld) save=MakeBody();
			bool isSame=false;
			JsonObject? jsonObjectKept=isNew ? null : FinishKept(supply,save.body,out isSame);
			if(jsonObjectKept!=null) {//this window's own try before, whose answer never came: what it stored is no change of somebody else's
				if(isSame) {
					return;
				}
				supplyOld=(Supply)ApiRowValues.FromJson(apiRowTable,jsonObjectKept["Supply"] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveSupply.OperationId,"Supply"),
					ApiOperations.SaveSupply.OperationId);
				supplySettingOld=SupplyReads.ToSetting(jsonObjectKept["Settings"] as JsonObject,supply.SupplyNum);
				save=MakeBody();
			}
			SupplySaved supplySaved=SupplyCalls.Area.Save<SupplySaved>(supply,ApiOperations.SaveSupply,save.body,
				funcReadETag:isNew ? (Func<string>?)null : () => {
					string eTag=SupplyCalls.Area.ReadETag(supply,supplyOld,"supply");
					if(save.settingsOld!=null && save.settings.Count>0) {
						CheckSettings(supply.SupplyNum,save.settings,save.settingsOld);
					}
					return eTag;
				},isCreating:isNew,what:"supply").Value!;
			supply.SupplyNum=supplySaved.Supply.SupplyNum??0;
		}

		///<summary>The answer to an earlier try of this supply's save that got none; null when there is no such, or when it was refused and did nothing. isSame: it was this save.</summary>
		private static JsonObject? FinishKept(Supply supply,JsonObject jsonObjectBody,out bool isSame) {
			try {
				return SupplyCalls.Area.FinishKept<JsonObject>(supply,ApiOperations.SaveSupply,null,jsonObjectBody,out isSame)?.Value;
			}
			catch(ApiException ex) when(SetupListCalls.IsRefused(ex)) {
				ApiLog.Write("LOST-CHANGES: a save without an answer was refused when it was sent again: "+ex.ToLogLine());
				isSame=false;
				return null;
			}
		}

		private static JsonObject ToSettings(SupplySetting supplySetting) {
			return new JsonObject { ["ReorderLevel"]=ToQty(supplySetting.ReorderLevel),["IsLotTracked"]=supplySetting.IsLotTracked,["IsImplant"]=supplySetting.IsImplant };
		}

		///<summary>Throws when a setting of jsonObjectSettings, which is about to be saved, is stored as neither what the window loaded nor what it is to be.</summary>
		private static void CheckSettings(long supplyNum,JsonObject jsonObjectSettings,JsonObject jsonObjectSettingsOld) {
			JsonObject jsonObjectStored=ToSettings(SupplyReads.ReadSetting(supplyNum));
			if(jsonObjectSettings.Any(x => !ChangedFields.IsSame(jsonObjectStored[x.Key],jsonObjectSettingsOld[x.Key]) && !ChangedFields.IsSame(jsonObjectStored[x.Key],x.Value))) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveSupply,"supply");
			}
		}

		///<summary>The columns the operation takes: of a new row all, else those that differ from the old one.</summary>
		private static JsonObject ToBody(ApiRowTable apiRowTable,TableBase row,TableBase? rowOld,ApiRowUse apiRowUse,params string[] arrayLeftOut) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(apiRowUse) && !arrayLeftOut.Contains(x.Column.Name))) {
				if(rowOld==null || !ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,row),ApiRowValues.FromField(apiRowField,rowOld))) {
					jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,row);
				}
			}
			return jsonObject;
		}

		///<summary>Quantities have two decimals.</summary>
		private static decimal ToQty(double qty) {
			return Math.Round((decimal)qty,2,MidpointRounding.AwayFromZero);
		}

		///<summary>Throws ApplicationException with the program's words for a supply in use.</summary>
		public static void DeleteSupply(long supplyNum) {
			try {
				SupplyCalls.Area.DeleteRow<Supply>(supplyNum);
			}
			catch(ApiException ex) when(IsInUse(ex)) {
				throw new ApplicationException(IsUsedByOrder(ex) ? Lans.g("Supplies","Supply is already in use on an order. Not allowed to delete.")
					: Lans.g("Supplies","Supply has stock history (receipts, uses, counts or dispensing). Hide it instead."),ex);
			}
		}

		///<summary>The same for a supplier.</summary>
		public static void DeleteSupplier(long supplierNum) {
			try {
				SupplyCalls.Area.DeleteRow<Supplier>(supplierNum);
			}
			catch(ApiException ex) when(IsInUse(ex)) {
				throw new ApplicationException(IsUsedByOrder(ex) ? Lans.g("Supplies","Supplier is already in use on an order. Not allowed to delete.")
					: Lans.g("Supplies","Supplier is already in use on a supply. Not allowed to delete."),ex);
			}
		}

		private static bool IsInUse(ApiException ex) {
			return ex.Status==409 && (ex.Code==ApiInUseException.CODE_IN_USE || ex.Code=="stock_history");
		}

		///<summary>By the kinds of record that the answer names; by its sentence when it names none.</summary>
		private static bool IsUsedByOrder(ApiException ex) {
			if(ex is ApiInUseException apiInUseException && apiInUseException.UsedBy.Count+apiInUseException.UsedByKinds.Count>0) {
				return apiInUseException.UsedBy.Select(x => x.Kind).Concat(apiInUseException.UsedByKinds.Select(x => x.kind)).Any(x => x.Contains("Order",StringComparison.OrdinalIgnoreCase));
			}
			return ex.Message.Contains(" on an order",StringComparison.Ordinal);
		}

		///<summary>A supplier with the sign-in to its website, which is sent only when it changed and is in no answer. supplierOld: null for a new one. Password null in both: one is kept, and stays.</summary>
		public static void SaveSupplier(Supplier supplier,Supplier? supplierOld) {
			ApiRowTable apiRowTable=ApiRowTables.Get<Supplier>();
			bool isNew=supplierOld==null;
			JsonObject jsonObjectBody=ToBody(apiRowTable,supplier,supplierOld,isNew ? ApiRowUse.Create : ApiRowUse.Update);
			if((supplier.UserName??"")!=(supplierOld?.UserName??"")) {
				jsonObjectBody["UserName"]=supplier.UserName??"";
			}
			if(supplier.Password!=(isNew ? "" : supplierOld!.Password) && !(isNew && supplier.Password==null)) {
				jsonObjectBody["Password"]=supplier.Password??"";
			}
			if(jsonObjectBody.Count==0) {
				return;
			}
			ApiOperation apiOperation=isNew ? apiRowTable.Create! : apiRowTable.Update!;
			JsonObject jsonObject=SupplyCalls.Area.Save<JsonObject>(supplier,apiOperation,jsonObjectBody,isNew ? null : SetupListCalls.Path(apiRowTable.Key,supplier.SupplierNum),
				isNew ? (Func<string>?)null : () => SupplyCalls.Area.ReadETag(supplier,supplierOld,"supplier"),isCreating:isNew,what:"supplier").Value!;
			if(isNew) {
				supplier.SupplierNum=((Supplier)ApiRowValues.FromJson(apiRowTable,jsonObject,apiOperation.OperationId)).SupplierNum;
			}
		}

		///<summary>A look at the password kept for a supplier's website: the API writes its line in the log, then answers it. To show only, never kept or logged.</summary>
		public static string ShowPassword(long supplierNum) {
			return SupplyCalls.Area.Save<SupplierPassword>(new object(),ApiOperations.ShowSupplierPassword,null,SetupListCalls.Path("SupplierNum",supplierNum)).Value!.Password;
		}

		///<summary>Up or Down: the supplies go past supplyNumPast, the one shown above or below them. saved: the list shown, so that the same move after an answer that never came
		///is known again and is no second step.</summary>
		public static void Move(object saved,List<long> listSupplyNums,long supplyNumPast,bool isUp) {
			SupplyCalls.Area.Save<ApiEmpty>(saved,ApiOperations.MoveSupplies,new MoveSuppliesRequest { SupplyNums=listSupplyNums,SupplyNumPast=supplyNumPast,
				Direction=isUp ? "Up" : "Down" });
		}

		///<summary>The default materials of a code, whole and in their order, merged with what somebody else changed since the window showed listShown. After "Yes" that list has what was taken over.
		///funcReadStored: the code's materials as they are stored now.</summary>
		public static void ReplaceMaterials(long codeNum,List<SupplyProcCode> listSupplyProcCodes,List<SupplyProcCode> listShown,Func<List<SupplyProcCode>> funcReadStored) {
			JsonObject ToBody(List<SupplyProcCode> list) => new JsonObject { [nameof(ReplaceSupplyProcCodesRequest.CodeNum)]=codeNum,
				[nameof(ReplaceSupplyProcCodesRequest.Items)]=new JsonArray(list.Select(x => (JsonNode?)new JsonObject { [nameof(SupplyProcCode.SupplyNum)]=x.SupplyNum,
					[nameof(SupplyProcCode.Quantity)]=ToQty(x.Quantity) }).ToArray()) };
			List<SupplyProcCode> listStored=new List<SupplyProcCode>();
			ChangedWhole.Save(ApiOperations.ReplaceSupplyProcCodes,"code",ToBody(listSupplyProcCodes),ToBody(listShown),() => ToBody(listStored=funcReadStored()),x => {
				if(x[nameof(ReplaceSupplyProcCodesRequest.ItemsOld)] is JsonArray jsonArrayOld) {//the API knows a row as it was read by its number, and refuses one without it
					for(int i=0;i<jsonArrayOld.Count;i++) {
						jsonArrayOld[i]![nameof(SupplyProcCode.SupplyProcCodeNum)]=listStored[i].SupplyProcCodeNum;
					}
				}
				SupplyCalls.Area.Save<SupplyProcCodesSaved>(listSupplyProcCodes,ApiOperations.ReplaceSupplyProcCodes,x);
			},(name,value) => {
				listShown.Clear();
				listShown.AddRange(value!.AsArray().Select(x => new SupplyProcCode { CodeNum=codeNum,SupplyNum=(long)x![nameof(SupplyProcCode.SupplyNum)]!,Quantity=(double)(decimal)x[nameof(SupplyProcCode.Quantity)]! }));
			});
		}
		#endregion Supplies and suppliers

		#region Orders
		///<summary>New Order: without items, not placed. saved: the window's, so that the button pressed again after an answer that never came makes no second one.</summary>
		public static void CreateOrder(object saved,long supplierNum) {
			SupplyCalls.Area.Save<JsonObject>(saved,ApiRowTables.Get<SupplyOrder>().Create!,new JsonObject { ["SupplierNum"]=supplierNum });
		}

		///<summary>Create Orders: one order for each supplier of these supplies, each with its quantity to order. isFromOrderQty: only those that have one, which is then used
		///up. Returns how many orders were made. saved: as for CreateOrder.</summary>
		public static int CreateOrders(object saved,List<long> listSupplyNums,bool isFromOrderQty) {
			return SupplyCalls.Area.Save<SupplyOrdersCreated>(saved,ApiOperations.CreateSupplyOrders,new CreateSupplyOrdersRequest { SupplyNums=listSupplyNums,
				FromOrderQty=isFromOrderQty ? true : (bool?)null },timeout:_timeoutLong).Value!.Items.Count;
		}

		///<summary>Edit Order's Save. isMarkingItems: the items that have no date get the order's received date. The API logs an order that is placed now.</summary>
		public static void UpdateOrder(SupplyOrder supplyOrder,SupplyOrder supplyOrderOld,bool isMarkingItems) {
			ApiRowTable apiRowTable=ApiRowTables.Get<SupplyOrder>();
			SupplyOrder supplyOrderNew=ToApi(supplyOrder);
			SupplyOrder supplyOrderLoaded=ToApi(supplyOrderOld);
			JsonObject jsonObjectBody=ToBody(apiRowTable,supplyOrderNew,supplyOrderLoaded,ApiRowUse.Update);
			if(isMarkingItems) {
				jsonObjectBody["MarkItemsReceived"]=true;
			}
			if(jsonObjectBody[nameof(SupplyOrder.DatePlaced)]!=null) {
				jsonObjectBody[nameof(SupplyOrder.UserNum)]=SetupListCalls.ToKey(supplyOrder.UserNum);//as the window has it, also when it is the one stored or nobody: left out, it would be whoever saves
			}
			if(jsonObjectBody.Count==0) {
				return;
			}
			SupplyCalls.Area.Save<JsonObject>(supplyOrder,apiRowTable.Update!,jsonObjectBody,SetupListCalls.Path(apiRowTable.Key,supplyOrder.SupplyOrderNum),
				() => SupplyCalls.Area.ReadETag(supplyOrderNew,supplyOrderLoaded,"order"),what:"order");
		}

		///<summary>An order that is not placed has no date there; the program's rows have one after 2200.</summary>
		private static SupplyOrder ToApi(SupplyOrder supplyOrder) {
			SupplyOrder supplyOrderApi=supplyOrder.Copy();
			if(supplyOrderApi.IsPending()) {
				supplyOrderApi.DatePlaced=DateTime.MinValue;
			}
			return supplyOrderApi;
		}

		///<summary>One item for each supply, those that are on the order already passed over.</summary>
		public static void AddItems(long supplyOrderNum,List<long> listSupplyNums) {
			SupplyCalls.Area.Save<JsonObject>(new object(),ApiOperations.AddSupplyOrderItems,new AddSupplyOrderItemsRequest { SupplyNums=listSupplyNums },
				SetupListCalls.Path("SupplyOrderNum",supplyOrderNum));
		}

		///<summary>More than was ordered is asked in the window, before.</summary>
		public static void Receive(List<SupplyReceiveLine> listSupplyReceiveLines) {
			SupplyCalls.Area.Save<SupplyLedgerList>(listSupplyReceiveLines,ApiOperations.ReceiveSupplies,new ReceiveSuppliesRequest { Answers=ToAnswer("more_than_ordered"),
				Lines=listSupplyReceiveLines.Where(x => Math.Round(x.Quantity,2)!=0).Select(x => new ReceiveSuppliesRequestLinesItem { SupplyOrderItemNum=x.SupplyOrderItemNum,
					Quantity=ToQty(x.Quantity),LotNumber=string.IsNullOrWhiteSpace(x.LotNumber) ? null : x.LotNumber.Trim(),DateExpiry=ToDate(x.DateExpiry) }).ToList() },timeout:_timeoutLong);
		}

		private static JsonElement ToAnswer(string question) {
			return JsonSerializer.SerializeToElement(new Dictionary<string,string> { [question]="Yes" });
		}

		private static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}
		#endregion Orders

		#region Stock
		public static void SetOnHand(long supplyNum,double qtyOnHand) {
			SupplyCalls.Area.Save<JsonObject>(new object(),ApiOperations.SetSupplyOnHand,new SetSupplyOnHandRequest { LevelOnHand=ToQty(qtyOnHand) },
				SetupListCalls.Path("SupplyNum",supplyNum));
		}

		public static void Adjust(long supplyNum,long supplyLotNum,double qtyChange,string reason) {
			SupplyCalls.Area.Save<JsonObject>(new object(),ApiOperations.AdjustSupplyStock,new AdjustSupplyStockRequest { SupplyLotNum=SetupListCalls.ToKey(supplyLotNum),
				Quantity=ToQty(qtyChange),Reason=reason },SetupListCalls.Path("SupplyNum",supplyNum));
		}

		///<summary>What each procedure used in the end. A lot of SupplyLotNum -1 is the API's choice, the one that expires soonest; below -1 it is new, by its number. A lot that
		///holds less is asked in the window, before. Returns the procedures that are no longer complete, for which nothing was taken.</summary>
		public static List<long> ConfirmMaterials(List<long> listProcNums,List<SupplyUsageLine> listSupplyUsageLines,string reasonImplantWithoutLot) {
			return SupplyCalls.Area.Save<SupplyMaterialsConfirmed>(listProcNums,ApiOperations.ConfirmSupplyMaterials,new ConfirmSupplyMaterialsRequest { ProcNums=listProcNums,
				Answers=ToAnswer("lot_short"),ReasonImplantWithoutLot=reasonImplantWithoutLot=="" ? null : reasonImplantWithoutLot,
				Lines=listSupplyUsageLines.Select(ToLine).ToList() },timeout:_timeoutLong).Value!.ProcNumsSkipped;
		}

		private static ConfirmSupplyMaterialsRequestLinesItem ToLine(SupplyUsageLine supplyUsageLine) {
			ConfirmSupplyMaterialsRequestLinesItem line=new ConfirmSupplyMaterialsRequestLinesItem { ProcNum=supplyUsageLine.ProcNum,SupplyNum=supplyUsageLine.SupplyNum,
				Quantity=ToQty(supplyUsageLine.Quantity) };
			if(supplyUsageLine.SupplyLotNum>0) {
				line.SupplyLotNum=supplyUsageLine.SupplyLotNum;
			}
			else if(supplyUsageLine.SupplyLotNum<-1) {
				line.LotNumber=supplyUsageLine.LotNumber;
				line.DateExpiry=ToDate(supplyUsageLine.DateExpiry);
			}
			else {
				line.Lot=supplyUsageLine.SupplyLotNum==-1 ? "Auto" : "None";
			}
			return line;
		}

		public static SupplyRepairResult Repair() {
			SupplyStockRepaired supplyStockRepaired=SupplyCalls.Area.Save<SupplyStockRepaired>(new object(),ApiOperations.RepairSupplyStock,null,timeout:_timeoutLong).Value!;
			return new SupplyRepairResult { CountProcs=supplyStockRepaired.ProcNums.Count,CountAwaiting=supplyStockRepaired.CountAwaiting,CountSupplies=supplyStockRepaired.CountSupplies,
				CountLots=supplyStockRepaired.CountLots };
		}
		#endregion Stock

		#region Counts
		///<summary>Saves a counted line of the count, or with SupplyCountNum 0 of the open one, made with it when there is none. isAdded: a scan, one more. Returns the line as it
		///is stored.</summary>
		public static SupplyCountLine SaveCountLine(SupplyCountLine supplyCountLine,bool isAdded) {
			bool isLotFound=supplyCountLine.SupplyLotNum==0 && !string.IsNullOrWhiteSpace(supplyCountLine.LotNumber);
			ApiSupplyCountLine apiSupplyCountLine=SupplyCalls.Area.Save<ApiSupplyCountLine>(supplyCountLine,ApiOperations.SaveSupplyCountLine,new SaveSupplyCountLineRequest {
				SupplyCountNum=SetupListCalls.ToKey(supplyCountLine.SupplyCountNum),SupplyNum=supplyCountLine.SupplyNum,SupplyLotNum=SetupListCalls.ToKey(supplyCountLine.SupplyLotNum),
				LotNumber=isLotFound ? supplyCountLine.LotNumber : null,DateExpiry=isLotFound ? ToDate(supplyCountLine.DateExpiry) : null,QtyCounted=ToQty(supplyCountLine.QtyCounted),
				IsAdded=isAdded ? true : (bool?)null }).Value!;
			//An existing lot's number and date are the lot's own: the line keeps those it was shown with.
			return new SupplyCountLine { SupplyCountLineNum=apiSupplyCountLine.SupplyCountLineNum??0,SupplyCountNum=apiSupplyCountLine.SupplyCountNum??0,
				SupplyNum=supplyCountLine.SupplyNum,SupplyLotNum=apiSupplyCountLine.SupplyLotNum??0,LotNumber=supplyCountLine.LotNumber,DateExpiry=supplyCountLine.DateExpiry,
				QtyProgram=(double)(apiSupplyCountLine.QtyProgram??0),QtyCounted=(double)(apiSupplyCountLine.QtyCounted??0),UserNum=apiSupplyCountLine.UserNum??0 };
		}

		///<summary>One that is gone already is done.</summary>
		public static void DeleteCountLine(long supplyCountLineNum) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("SupplyCountLineNum",supplyCountLineNum);
			try {
				SupplyCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.DeleteSupplyCountLine,null,dictPath,
					() => SupplyCalls.Area.Read<JsonObject>(ApiOperations.GetSupplyCountLine,dictPath).ETag);
			}
			catch(ApiException ex) when(ex.Status==404) {
				ApiLog.Write("MA-ROUTE-ACCT: a line of a stock count was gone already: "+ex.ToLogLine());
			}
		}

		///<summary>Returns how many lines went into stock, of the whole count.</summary>
		public static int PostCount(long supplyCountNum,string reason) {
			return SupplyCalls.Area.Save<SupplyCountPosted>(new object(),ApiOperations.PostSupplyCount,new PostSupplyCountRequest { Reason=reason },
				SetupListCalls.Path("SupplyCountNum",supplyCountNum),timeout:_timeoutLong).Value!.LinesAdjusted;
		}

		public static void ResumeCount(long supplyCountNum) {
			SupplyCalls.Area.Save<JsonObject>(new object(),ApiOperations.ResumeSupplyCount,null,SetupListCalls.Path("SupplyCountNum",supplyCountNum),timeout:_timeoutLong);
		}

		public static void DiscardCount(long supplyCountNum) {
			SupplyCalls.Area.Save<JsonObject>(new object(),ApiOperations.DiscardSupplyCount,new DiscardSupplyCountRequest(),SetupListCalls.Path("SupplyCountNum",supplyCountNum));
		}
		#endregion Counts
	}
}
