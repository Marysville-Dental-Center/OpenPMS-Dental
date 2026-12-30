// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): supplies, their orders, stock, count and materials, the usage report, the dispensary and the equipment.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SuppliesArea;

namespace ApiTrialTests.Reads {
	public static class SupplyAreaReads {
		private const string PREFIX=ReadResult.NAME+".";
		private const int COUNT=10;
		private static readonly DateTime _dateFirst=DateTime.MinValue.AddDays(1);

		public static IEnumerable<ReadTrial> Get() {
			#region Supplies
			yield return new ReadTrial("Supplies, the list") { Covers=new[] { "SupplyReads.GetSupplies" },Operations=new[] { ApiOperations.ListSuppliesShown },Cases=GetSupplyLists };
			yield return new ReadTrial("Suppliers with their sign-in") { Covers=new[] { "Suppliers.GetAllWithSignIn","Suppliers.GetOneWithSignIn" },Operations=new[] { ApiOperations.ListSuppliersShown },
				Rights=new[] { EnumPermType.SupplierEdit },Cases=x => new[] { new ReadCase("the list",() => Suppliers.GetAllWithSignIn()) {
					Rules=new ReadRules { OrderColumns={ [ReadResult.NAME]=nameof(Supplier.Name) },ColumnsLeftOut=new[] { nameof(Supplier.Password) } } } }
					.Concat(x.GetNums("SELECT SupplierNum FROM supplier ORDER BY (Password='') ,SupplierNum LIMIT 5").Append(long.MaxValue).Select(supplierNum => new ReadCase("SupplierNum "+supplierNum,() => {
						Supplier? supplier=Suppliers.GetOneWithSignIn(supplierNum);
						return supplier==null ? null : new { supplier.SupplierNum,supplier.Name,supplier.UserName,HasPassword=supplier.Password!="",supplier.Note };
					}))) };
			yield return MakeByNum("Supplies.GetSupply","supply","SupplyNum",ApiRowTables.Get<Supply>().Get!,x => Supplies.GetSupply(x));
			yield return new ReadTrial("Supplies.GetByScan") { Covers=new[] { "Supplies.GetByScan" },Operations=new[] { ApiRowTables.Get<Supply>().List! },
				Cases=x => x.GetNums("SELECT SupplyNum FROM supply WHERE TRIM(BarCodeOrID)<>'' OR TRIM(CatalogNumber)<>'' ORDER BY SupplyNum LIMIT "+COUNT).Append(0).Select(supplyNum => new ReadCase("the code of SupplyNum "+supplyNum,
					() => Supplies.GetByScan(GetCode(x,supplyNum)))) };
			#endregion Supplies
			#region Orders
			yield return new ReadTrial("SupplyOrders.GetList") { Covers=new[] { "SupplyOrders.GetList" },Operations=new[] { ApiRowTables.Get<SupplyOrder>().List! },
				Cases=x => x.GetNums("SELECT DISTINCT SupplierNum FROM supplyorder WHERE SupplierNum>0 ORDER BY SupplierNum LIMIT "+COUNT).Append(0).SelectMany(supplierNum => new[] { false,true }.Select(isWithReceived =>
					new ReadCase("SupplierNum "+supplierNum+(isWithReceived ? " with those received" : ""),() => SetPending(SupplyOrders.GetList(supplierNum,isWithReceived))))) };
			yield return MakeByNum("SupplyOrders.GetOne","supplyorder","SupplyOrderNum",ApiRowTables.Get<SupplyOrder>().Get!,x => SetPending(new[] { SupplyOrders.GetOne(x) }));
			yield return MakeByNum("SupplyOrderItems.GetItemsInfoForOrder","supplyorder","SupplyOrderNum",ApiOperations.GetSupplyOrderWhole,x => SupplyOrderItems.GetItemsInfoForOrder(x),
				new ReadRules { Keys={ [ReadResult.NAME]="SupplyOrderItemNum" } });
			yield return MakeByNum("SupplyOrderItems.GetSupplyItemsForOrder","supplyorder","SupplyOrderNum",ApiOperations.GetSupplyOrderWhole,x => SupplyOrderItems.GetSupplyItemsForOrder(x),
				new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } });//Edit Order goes through all of them
			yield return MakeByNum("SupplyReads.GetOrderLines","supplyorder","SupplyOrderNum",ApiOperations.GetSupplyOrderWhole,x => SupplyReads.GetOrderLines(x).Select(y => new { y.Item.SupplyOrderItemNum,y.Item.SupplyNum,
				y.Item.Qty,y.Item.Price,y.Item.DateReceived,y.Supply?.CatalogNumber,y.Supply?.Descript,y.IsLotTracked,y.QtyReceived }).ToList(),new ReadRules { Keys={ [ReadResult.NAME]="SupplyOrderItemNum" },
				TablesWithoutOrder=new[] { ReadResult.NAME } });//the same rows
			yield return MakeByNum("SupplyOrderItems.SelectOne","supplyorderitem","SupplyOrderItemNum",ApiRowTables.Get<SupplyOrderItem>().Get!,x => SupplyOrderItems.SelectOne(x));
			yield return new ReadTrial("SupplyNeededs.CreateObjects") { Covers=new[] { "SupplyNeededs.CreateObjects" },Operations=new[] { ApiRowTables.Get<SupplyNeeded>().List! },
				Cases=x => new[] { new ReadCase("all",() => SupplyNeededs.CreateObjects()) } };
			#endregion Orders
			#region Stock
			yield return new ReadTrial("Supply, its stock") { Covers=new[] { "SupplyReads.GetStock","SupplyLedgers.GetSumWithoutLot" },Operations=new[] { ApiOperations.GetSupplyStock },
				Cases=x => GetSuppliesMoved(x).SelectMany(supplyNum => new[] {
					new ReadCase("SupplyNum "+supplyNum,() => SupplyReads.GetStock(supplyNum,hasMovements:true)) { Rules=new ReadRules { Keys={ [PREFIX+"ListLots"]="SupplyLotNum" } } },
					new ReadCase("SupplyNum "+supplyNum+", what has no lot",() => SupplyLedgers.GetSumWithoutLot(supplyNum)) }) };
			yield return new ReadTrial("Lots of supplies") { Covers=new[] { "SupplyLots.GetForSupplies","SupplyLots.GetMany" },Operations=new[] { ApiRowTables.Get<SupplyLot>().List! },
				Cases=x => new[] { false,true }.Select(isEmptyIncluded => new ReadCase(isEmptyIncluded ? "all" : "those with stock",
						() => SupplyLots.GetForSupplies(x.GetNums("SELECT SupplyNum FROM supply ORDER BY SupplyNum LIMIT 600"),isEmptyIncluded)))
					.Append(new ReadCase("by their numbers",() => SupplyLots.GetMany(x.GetNums("SELECT SupplyLotNum FROM supplylot ORDER BY SupplyLotNum LIMIT 600").Append(long.MaxValue).ToList())) {
						Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };//each caller looks them up by number
			yield return new ReadTrial("Stock count, the open one") { Covers=new[] { "SupplyReads.GetCountOpen" },Operations=new[] { ApiOperations.GetSupplyCountOpen },Cases=x => new[] {
				new ReadCase("what Supply Inventory says",() => InventoryTracking.GetOpenCountDescription()),new ReadCase("its lines and rows",() => ShowCount(GetSuppliesMoved(x))) {
					Rules=new ReadRules { Keys={ [PREFIX+"Rows"]="SupplyNum,SupplyLotNum" } } } } };
			#endregion Stock
			#region Procedures, the report, the dispensary
			yield return new ReadTrial("Materials of procedures") { Covers=new[] { "SupplyReads.GetMaterials" },Operations=new[] { ApiOperations.GetSupplyMaterials },Cases=x => GetProcs(x).Select(procNum => new ReadCase("ProcNum "+procNum,
				() => ShowMaterials(new List<long> { procNum }))).Append(new ReadCase("all of these",() => ShowMaterials(GetProcs(x)))).Select(y => {
					y.Rules=new ReadRules { TablesWithoutOrder=new[] { PREFIX+"ListHeld",PREFIX+"ListDefaults",PREFIX+"ListSupplies",PREFIX+"ListLots",PREFIX+"ListSettings",PREFIX+"ListProcNumsAwaiting" },//the window groups and sorts them
						Keys={ [PREFIX+"ListHeld"]="ProcNum,SupplyNum,SupplyLotNum",[PREFIX+"ListDefaults"]="ProcNum,SupplyNum,SupplyLotNum",[PREFIX+"ListProcNumsAwaiting"]=ReadTable.COLUMN_VALUE } };
					return y;
				}) };
			yield return new ReadTrial("SupplyProcPendings.GetTableAll") { Covers=new[] { "SupplyProcPendings.GetTableAll" },Operations=new[] { ApiOperations.ListSupplyProcPendingsShown },
				Cases=x => new[] { new ReadCase("all",() => SupplyProcPendings.GetTableAll()) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="SupplyProcPendingNum" } } } } };
			yield return new ReadTrial("DispSupplies.RefreshDispensary") { Covers=new[] { "DispSupplies.RefreshDispensary" },Operations=new[] { ApiOperations.ListDispSuppliesShown },
				Cases=x => x.GetNums("SELECT DISTINCT ProvNum FROM dispsupply WHERE ProvNum>0 ORDER BY ProvNum LIMIT "+COUNT).Append(long.MaxValue).Select(provNum => new ReadCase("ProvNum "+provNum,() => DispSupplies.RefreshDispensary(provNum))) };
			#endregion Procedures, the report, the dispensary
			yield return new ReadTrial("Equipment") { Covers=new[] { "Equipments.GetList","Equipments.HasExisting","Equipments.GenerateSerialNum" },Operations=new[] { ApiRowTables.Get<Equipment>().List! },Cases=GetEquipmentCases };
		}

		#region What is asked
		///<summary>A row, or what belongs to one: the first ones, the last one, and one that is gone.</summary>
		private static ReadTrial MakeByNum(string method,string table,string column,ApiOperation apiOperation,Func<long,object?> func,ReadRules? readRules=null) {
			return new ReadTrial(method) { Covers=new[] { method },Operations=new[] { apiOperation },Cases=x => x.GetNums("SELECT "+column+" FROM "+table+" ORDER BY "+column+" LIMIT "+COUNT)
				.Concat(x.GetNums("SELECT "+column+" FROM "+table+" ORDER BY "+column+" DESC LIMIT 1")).Append(long.MaxValue).Distinct().Select(num => new ReadCase(column+" "+num,() => func(num)) { Rules=readRules??new ReadRules() }) };
		}

		private static IEnumerable<ReadCase> GetSupplyLists(ReadData readData) {
			ReadCase Make(string name,List<long>? listSupplierNums,bool isHiddenIncluded,string textFind,List<long>? listCategories) => new ReadCase(name,
				() => SupplyReads.GetSupplies(listSupplierNums,isHiddenIncluded,textFind,listCategories,hasSuppliers:true)) { Rules=new ReadRules { OrderColumns={ [PREFIX+"ListSupplies"]="Category,ItemOrder",
					[PREFIX+"ListSuppliers"]=nameof(Supplier.Name) },ColumnsLeftOut=new[] { nameof(Supplier.UserName),nameof(Supplier.Password) } } };
			yield return Make("all",null,true,"",null);
			yield return Make("without the hidden ones",null,false,"",null);
			yield return Make("with a word",null,true,"a",null);
			yield return Make("no supplier",new List<long>(),true,"",null);
			foreach(long supplierNum in readData.GetNums("SELECT DISTINCT SupplierNum FROM supply ORDER BY SupplierNum LIMIT 3")) {
				yield return Make("SupplierNum "+supplierNum,new List<long> { supplierNum },true,"",null);
			}
			foreach(long category in readData.GetNums("SELECT DISTINCT Category FROM supply ORDER BY Category LIMIT 3")) {
				yield return Make("Category "+category,null,true,"",new List<long> { category });
			}
		}

		///<summary>The scan's text stays out of the names.</summary>
		private static string GetCode(ReadData readData,long supplyNum) {
			using DataTable table=new DataConnectionBase.DataConnection().GetTable("SELECT CASE WHEN TRIM(BarCodeOrID)<>'' THEN BarCodeOrID ELSE CatalogNumber END FROM supply WHERE SupplyNum="+supplyNum);
			return table.Rows.Count==0 ? "no such code" : table.Rows[0][0].ToString()!;
		}

		private static List<long> GetSuppliesMoved(ReadData readData) {
			return readData.GetNums("SELECT SupplyNum FROM supply ORDER BY (SELECT COUNT(*) FROM supplyledger WHERE supplyledger.SupplyNum=supply.SupplyNum) DESC,SupplyNum LIMIT "+COUNT);
		}

		private static List<long> GetProcs(ReadData readData) {
			return readData.GetNums("SELECT ProcNum FROM supplyprocpending WHERE ProcNum>0 ORDER BY SupplyProcPendingNum LIMIT "+COUNT)
				.Concat(readData.GetNums("SELECT ProcNum FROM supplyledger WHERE ProcNum>0 GROUP BY ProcNum ORDER BY COUNT(*) DESC,ProcNum LIMIT "+COUNT))
				.Concat(readData.GetNums("SELECT ProcNum FROM procedurelog WHERE ProcStatus=2 ORDER BY ProcNum LIMIT 2")).Distinct().ToList();
		}

		private static IEnumerable<ReadCase> GetEquipmentCases(ReadData readData) {
			foreach(EnumEquipmentDisplayMode enumEquipmentDisplayMode in Enum.GetValues<EnumEquipmentDisplayMode>()) {
				yield return new ReadCase(enumEquipmentDisplayMode+", all days",() => Equipments.GetList(_dateFirst,DateTime.MaxValue,enumEquipmentDisplayMode,""));
				yield return new ReadCase(enumEquipmentDisplayMode+", three years, with a word",() => Equipments.GetList(readData.Now.Date.AddYears(-3),readData.Now.Date,enumEquipmentDisplayMode,"E"));
			}
			foreach(long equipmentNum in readData.GetNums("SELECT EquipmentNum FROM equipment WHERE SerialNumber!='' ORDER BY EquipmentNum LIMIT 3")) {//Edit Equipment asks only for a number that is there
				yield return new ReadCase("the serial number of EquipmentNum "+equipmentNum+" on another",() => Equipments.HasExisting(new Equipment { SerialNumber=GetSerialNumber(equipmentNum).ToLowerInvariant() }));
				yield return new ReadCase("the serial number of EquipmentNum "+equipmentNum+" on itself",() => Equipments.HasExisting(new Equipment { EquipmentNum=equipmentNum,SerialNumber=GetSerialNumber(equipmentNum) }));
			}
			yield return new ReadCase("a new serial number",() => Equipments.GenerateSerialNum().Length);//by chance: only that there is one
		}

		private static string GetSerialNumber(long equipmentNum) {
			using DataTable table=new DataConnectionBase.DataConnection().GetTable("SELECT SerialNumber FROM equipment WHERE EquipmentNum="+equipmentNum);
			return table.Rows[0][0].ToString()!;
		}
		#endregion What is asked

		#region What is compared
		///<summary>An order that is not placed has one of several days after 2200 in the table, and the API says that it has none (SupplyOrder.IsPending): one day for all of them.</summary>
		private static List<SupplyOrder> SetPending(IEnumerable<SupplyOrder?> supplyOrders) {
			List<SupplyOrder> listSupplyOrders=supplyOrders.Where(x => x!=null).Select(x => x!).ToList();
			listSupplyOrders.FindAll(x => x.IsPending()).ForEach(x => x.DatePlaced=new DateTime(2300,1,1));
			return listSupplyOrders;
		}

		private static object ShowCount(List<long> listSupplyNums) {
			SupplyCountToShow supplyCountToShow=SupplyReads.GetCountOpen(hasLines:true,listSupplyNums);
			return new { supplyCountToShow.Count,supplyCountToShow.ListLines,Supplies=listSupplyNums.Select(x => supplyCountToShow.GetSupply(x)).ToList(),
				Rows=listSupplyNums.SelectMany(x => supplyCountToShow.GetRows(x)).Select(x => new { x.SupplyNum,x.SupplyLotNum,x.LotNumber,x.DateExpiry,x.QtyProgram }).ToList() };
		}

		///<summary>Of a procedure what the window shows.</summary>
		private static object ShowMaterials(List<long> listProcNums) {
			SupplyMaterialsToShow supplyMaterialsToShow=SupplyReads.GetMaterials(listProcNums);
			return new { ListProcedures=supplyMaterialsToShow.ListProcedures.Select(x => new { x.ProcNum,x.PatNum,x.ProcDate,x.ProcStatus,x.ToothNum,x.CodeNum }).ToList(),supplyMaterialsToShow.ListProcNumsAwaiting,
				supplyMaterialsToShow.ListHeld,supplyMaterialsToShow.ListDefaults,supplyMaterialsToShow.ListSupplies,supplyMaterialsToShow.ListLots,
				ListSettings=supplyMaterialsToShow.ListSupplies.Select(x => (supplyMaterialsToShow.ListSettings.Find(y => y.SupplyNum==x.SupplyNum)??SupplySettings.CreateDefault(x.SupplyNum)))
					.Select(x => new { x.SupplyNum,x.IsLotTracked,x.IsImplant,x.ReorderLevel }).ToList() };
		}
		#endregion What is compared
	}
}
