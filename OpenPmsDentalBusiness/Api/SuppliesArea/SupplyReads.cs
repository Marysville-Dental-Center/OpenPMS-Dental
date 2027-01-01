// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): what the windows of supplies show, each with one question to the OpenPMS API, or the same from the database.
// The lists that are rows of one table, and the tables that a window had before, are read where they were: Suppliers, Supplies, SupplyOrders, SupplyOrderItems and their like.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SuppliesArea {
	///<summary>The supplies that the Supplies window lists.</summary>
	public sealed class SuppliesToShow {
		///<summary>By the category's place, then the supply's.</summary>
		public List<Supply> ListSupplies { get; }
		///<summary>All suppliers by name (Suppliers.GetAll), when they were asked for. Null otherwise.</summary>
		public List<Supplier>? ListSuppliers { get; }
		private readonly Dictionary<long,SupplySetting>? _dictSettings;

		internal SuppliesToShow(List<Supply> listSupplies,Dictionary<long,SupplySetting>? dictSettings,List<Supplier>? listSuppliers) {
			ListSupplies=listSupplies;
			ListSuppliers=listSuppliers;
			_dictSettings=dictSettings;
		}

		///<summary>The settings of a listed supply, the defaults when it has none. Null when they did not come with the list: Edit Supply then reads them.</summary>
		public SupplySetting? GetSetting(long supplyNum) {
			if(_dictSettings==null) {
				return null;
			}
			return _dictSettings.TryGetValue(supplyNum,out SupplySetting? supplySetting) ? supplySetting.Copy() : SupplySettings.CreateDefault(supplyNum);
		}
	}

	///<summary>An item of an order.</summary>
	public sealed class SupplyOrderLine {
		public SupplyOrderItem Item { get; internal set; }=new SupplyOrderItem();
		///<summary>Null when it is gone.</summary>
		public Supply? Supply { get; internal set; }
		///<summary>False when its supply or the category of that is gone: Supply Orders leaves it out, and Receive shows it.</summary>
		public bool IsShownOnOrder { get; internal set; }
		public bool IsLotTracked { get; internal set; }
		///<summary>What was received of it so far.</summary>
		public double QtyReceived { get; internal set; }
	}

	///<summary>One movement of a supply's stock, with what it is shown by.</summary>
	public sealed class SupplyMovement {
		public SupplyLedger SupplyLedger { get; internal set; }=new SupplyLedger();
		///<summary>"" without a patient; the number of one who is gone.</summary>
		public string PatientName { get; internal set; }="";
		///<summary>The movement names an order's item, and that or its order is gone.</summary>
		public bool IsOrderGone { get; internal set; }
		///<summary>Of the order that the movement names; 0001-01-01 while it is not placed.</summary>
		public DateTime DateOrderPlaced { get; internal set; }
	}

	///<summary>A supply with its settings, its lots and, when asked for, its movements.</summary>
	public sealed class SupplyStockToShow {
		public Supply Supply { get; internal set; }=new Supply();
		public SupplySetting Setting { get; internal set; }=new SupplySetting();
		///<summary>What its movements without a lot come to.</summary>
		public double QtyWithoutLot { get; internal set; }
		///<summary>All of them, also those with nothing left, in the order they are used.</summary>
		public List<SupplyLot> ListLots { get; internal set; }=new List<SupplyLot>();
		///<summary>By their time. Empty when not asked for.</summary>
		public List<SupplyMovement> ListMovements { get; internal set; }=new List<SupplyMovement>();
	}

	///<summary>The office's stock count that is open or being posted.</summary>
	public sealed class SupplyCountToShow {
		///<summary>Null while none is open.</summary>
		public SupplyCount? Count { get; internal set; }
		///<summary>What Supply Inventory says of it. Null while none is open.</summary>
		public string? Description { get; internal set; }
		///<summary>Its saved lines, in the order they were first counted, with the number and the date of their lots.</summary>
		public List<SupplyCountLine> ListLines { get; internal set; }=new List<SupplyCountLine>();
		private readonly Dictionary<long,Supply> _dictSupplies=new Dictionary<long,Supply>();
		private readonly Dictionary<long,List<SupplyCountLine>> _dictRows=new Dictionary<long,List<SupplyCountLine>>();

		///<summary>Of a line or of what was asked for besides. Null when it is gone.</summary>
		public Supply? GetSupply(long supplyNum) {
			return _dictSupplies.TryGetValue(supplyNum,out Supply? supply) ? supply : null;
		}

		///<summary>What a supply is counted in, with what the ledger has now (InventoryTracking.GetCountLines). From the database it is read when it is asked for.</summary>
		public List<SupplyCountLine> GetRows(long supplyNum) {
			return _dictRows.TryGetValue(supplyNum,out List<SupplyCountLine>? listRows) ? listRows : InventoryTracking.GetCountLines(supplyNum);
		}

		internal void Add(Supply supply,List<SupplyCountLine>? listRows) {
			_dictSupplies[supply.SupplyNum]=supply;
			if(listRows!=null) {
				_dictRows[supply.SupplyNum]=listRows;
			}
		}
	}

	///<summary>What procedures hold of the supplies, and what their codes expect.</summary>
	public sealed class SupplyMaterialsToShow {
		///<summary>In the order they were asked for, without those that are gone. From the API with what the window shows of them: ProcNum, PatNum, ProcDate, ProcStatus, ToothNum and CodeNum.</summary>
		public List<Procedure> ListProcedures { get; internal set; }=new List<Procedure>();
		///<summary>Those that await materials.</summary>
		public List<long> ListProcNumsAwaiting { get; internal set; }=new List<long>();
		///<summary>Per procedure, supply and lot.</summary>
		public List<SupplyUsageLine> ListHeld { get; internal set; }=new List<SupplyUsageLine>();
		///<summary>Of those that await materials (InventoryTracking.GetDefaultMaterials, isLotAuto).</summary>
		public List<SupplyUsageLine> ListDefaults { get; internal set; }=new List<SupplyUsageLine>();
		///<summary>Of Held and Defaults, as the three lists after it.</summary>
		public List<Supply> ListSupplies { get; internal set; }=new List<Supply>();
		public List<SupplyLot> ListLots { get; internal set; }=new List<SupplyLot>();
		public List<SupplySetting> ListSettings { get; internal set; }=new List<SupplySetting>();
	}

	///<summary>One question for each window. Each throws ApiException when it is asked through the API and gets no answer.</summary>
	public static class SupplyReads {
		public const int TEXT_LENGTH_MAX=255;

		///<summary>Whether this build reads the area through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Supplies);
		}

		#region Supplies
		///<summary>listSupplierNums and listCategories null: all.</summary>
		public static SuppliesToShow GetSupplies(List<long>? listSupplierNums,bool isHiddenIncluded,string textFind,List<long>? listCategories,bool hasSuppliers=false) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.Supplies)) {
				return new SuppliesToShow(Supplies.GetList(listSupplierNums,isHiddenIncluded,textFind,listCategories),null,hasSuppliers ? Suppliers.GetAll() : null);
			}
			Dictionary<long,SupplySetting> dictSettings=new Dictionary<long,SupplySetting>();
			if((listSupplierNums!=null && listSupplierNums.Count==0) || textFind.Length>TEXT_LENGTH_MAX) {
				return new SuppliesToShow(new List<Supply>(),dictSettings,hasSuppliers ? Suppliers.GetAll() : null);//no supply has it
			}
			ApiAnswerPages apiAnswerPages=ApiAnswerPages.Read(ApiOperations.ListSuppliesShown,x => (x.Number("SupplyNum"),0),null,("SupplierNums",listSupplierNums==null ? null : ApiAnswer.ToText(listSupplierNums)),
				("Categories",listCategories==null ? null : ApiAnswer.ToText(listCategories)),("IncludeHidden",isHiddenIncluded ? "true" : null),("Search",textFind=="" ? null : textFind),
				("Parts",hasSuppliers ? "Suppliers" : null));
			foreach(ApiAnswer apiAnswer in apiAnswerPages.Items) {
				AddSetting(apiAnswer,dictSettings);
			}
			return new SuppliesToShow(apiAnswerPages.Items.Select(x => x.Row<Supply>()).ToList(),dictSettings,hasSuppliers ? apiAnswerPages.First.Rows<Supplier>("Suppliers") : null);
		}

		///<summary>By name, with UserName. Password is null where one is kept, else blank: the answer never has it.</summary>
		internal static List<Supplier> GetSuppliersShown() {
			return ApiAnswer.Send(ApiOperations.ListSuppliersShown).Parts("Items").Select(x => {
				Supplier supplier=x.Row<Supplier>();
				supplier.UserName=x.Text("UserName");
				supplier.SetColumnsKnown(nameof(Supplier.UserName));//also one that is empty
				supplier.Password=x.YesNo("HasPassword") ? null : "";
				return supplier;
			}).ToList();
		}

		private static void AddSetting(ApiAnswer supplyShown,Dictionary<long,SupplySetting> dictSettings) {
			ApiAnswer? setting=supplyShown.PartOrNull("Settings");
			if(setting!=null) {
				dictSettings[supplyShown.Number("SupplyNum")]=ToSetting(setting);
			}
		}

		///<summary>The settings as the OpenPMS API has them now, for a save that compares them: the defaults for a supply without any, or that is gone.</summary>
		internal static SupplySetting ReadSetting(long supplyNum) {
			ApiAnswer? setting=ApiAnswer.SendOrNull(ApiOperations.GetSupplyStock,SetupListCalls.Path("SupplyNum",supplyNum),("Limit","0"))?.Part("Supply").PartOrNull("Settings");
			return setting==null ? SupplySettings.CreateDefault(supplyNum) : ToSetting(setting);
		}

		///<summary>Of a save's answer; null: all have their defaults.</summary>
		internal static SupplySetting ToSetting(JsonObject? jsonObject,long supplyNum) {
			return jsonObject==null ? SupplySettings.CreateDefault(supplyNum) : new SupplySetting { SupplyNum=supplyNum,ReorderLevel=(double?)jsonObject["ReorderLevel"]??0,
				IsLotTracked=(bool?)jsonObject["IsLotTracked"]??false,IsImplant=(bool?)jsonObject["IsImplant"]??false };
		}

		private static SupplySetting ToSetting(ApiAnswer apiAnswer) {
			return new SupplySetting { SupplySettingNum=apiAnswer.Number("SupplySettingNum"),SupplyNum=apiAnswer.Number("SupplyNum"),ReorderLevel=apiAnswer.Amount("ReorderLevel"),
				IsLotTracked=apiAnswer.YesNo("IsLotTracked"),IsImplant=apiAnswer.YesNo("IsImplant") };
		}
		#endregion Supplies

		#region Orders
		///<summary>The order's items, those of a place by number. None for an order that is gone, or 0.</summary>
		public static List<SupplyOrderLine> GetOrderLines(long supplyOrderNum) {
			Meth.NoCheckMiddleTierRole();
			if(supplyOrderNum==0) {
				return new List<SupplyOrderLine>();
			}
			if(ApiRouting.IsReadRouted(ApiArea.Supplies)) {
				ApiAnswer? order=ApiAnswer.SendOrNull(ApiOperations.GetSupplyOrderWhole,SetupListCalls.Path("SupplyOrderNum",supplyOrderNum));
				return order==null ? new List<SupplyOrderLine>() : order.Parts("Items").Select(x => new SupplyOrderLine { Item=x.Part("Item").Row<SupplyOrderItem>(),
					Supply=x.PartOrNull("Supply")?.Row<Supply>(),IsShownOnOrder=x.YesNo("IsShownOnOrder"),IsLotTracked=x.YesNo("IsLotTracked"),QtyReceived=Math.Round(x.Amount("QuantityReceived"),2) }).ToList();
			}
			List<SupplyOrderItem> listSupplyOrderItems=SupplyOrderItems.GetSupplyItemsForOrder(supplyOrderNum);
			List<Supply> listSupplies=Supplies.GetMany(listSupplyOrderItems.Select(x => x.SupplyNum).Distinct().ToList());
			List<SupplySetting> listSupplySettings=SupplySettings.GetForSupplies(listSupplies.Select(x => x.SupplyNum).ToList());
			List<SupplyLedger> listReceipts=SupplyLedgers.GetReceiptsForOrderItems(listSupplyOrderItems.Select(x => x.SupplyOrderItemNum).ToList());
			return listSupplyOrderItems.Select(x => {
				Supply? supply=listSupplies.Find(y => y.SupplyNum==x.SupplyNum);
				return new SupplyOrderLine { Item=x,Supply=supply,IsShownOnOrder=supply!=null && Defs.GetDef(DefCat.SupplyCats,supply.Category)!=null,
					IsLotTracked=listSupplySettings.Find(y => y.SupplyNum==x.SupplyNum)?.IsLotTracked??false,
					QtyReceived=Math.Round(listReceipts.Where(y => y.SupplyOrderItemNum==x.SupplyOrderItemNum).Sum(y => y.Quantity),2) };
			}).ToList();
		}

		///<summary>An order that is not placed has no date in the API, and one after 2200 in the program (SupplyOrder.IsPending).</summary>
		[return: NotNullIfNotNull("supplyOrder")]
		internal static SupplyOrder? ToOrder(SupplyOrder? supplyOrder) {
			if(supplyOrder!=null && supplyOrder.DatePlaced.Year<1880) {
				supplyOrder.DatePlaced=new DateTime(2300,1,1);
			}
			return supplyOrder;
		}

		///<summary>SupplyOrderItems.GetItemsInfoForOrder.</summary>
		internal static DataTable GetTableOrderItems(long supplyOrderNum) {
			DataTable table=MakeTable(("CatalogNumber",typeof(string)),("Descript",typeof(string)),("Qty",typeof(int)),("Price",typeof(double)),("SupplyOrderItemNum",typeof(long)),("SupplyNum",typeof(long)),
				("DateReceived",typeof(DateTime)));
			foreach(SupplyOrderLine x in GetOrderLines(supplyOrderNum).Where(x => x.IsShownOnOrder)) {
				table.Rows.Add(x.Supply?.CatalogNumber,x.Supply?.Descript,x.Item.Qty,x.Item.Price,x.Item.SupplyOrderItemNum,x.Item.SupplyNum,x.Item.DateReceived);
			}
			return table;
		}
		#endregion Orders

		#region Stock
		///<summary>Null when the supply is gone.</summary>
		public static SupplyStockToShow? GetStock(long supplyNum,bool hasMovements) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.Supplies)) {
				return GetStockDirect(supplyNum,hasMovements);
			}
			ApiAnswer first;
			List<SupplyMovement> listMovements=new List<SupplyMovement>();
			if(hasMovements) {
				ApiAnswerPages apiAnswerPages;
				try {
					apiAnswerPages=ApiAnswerPages.Read(ApiOperations.GetSupplyStock,x => (x.Number("SupplyLedgerNum"),0),SetupListCalls.Path("SupplyNum",supplyNum));
				}
				catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
					return null;
				}
				first=apiAnswerPages.First;
				listMovements=apiAnswerPages.Items.Select(ToMovement).ToList();
			}
			else {
				ApiAnswer? apiAnswer=ApiAnswer.SendOrNull(ApiOperations.GetSupplyStock,SetupListCalls.Path("SupplyNum",supplyNum),("Limit","0"));
				if(apiAnswer==null) {
					return null;
				}
				first=apiAnswer;
			}
			ApiAnswer supplyShown=first.Part("Supply");
			ApiAnswer? setting=supplyShown.PartOrNull("Settings");
			return new SupplyStockToShow { Supply=supplyShown.Row<Supply>(),Setting=setting==null ? SupplySettings.CreateDefault(supplyNum) : ToSetting(setting),QtyWithoutLot=first.Amount("QtyWithoutLot"),
				ListLots=first.Rows<SupplyLot>("Lots"),ListMovements=listMovements };
		}

		private static SupplyMovement ToMovement(ApiAnswer apiAnswer) {
			SupplyLedger supplyLedger=new SupplyLedger { SupplyLedgerNum=apiAnswer.Number("SupplyLedgerNum"),SupplyNum=apiAnswer.Number("SupplyNum"),SupplyLotNum=apiAnswer.Number("SupplyLotNum"),
				LedgerType=SetupListCalls.ToEnum<SupplyLedgerType>(apiAnswer.Text("LedgerType"),apiAnswer.OperationId,"LedgerType"),Quantity=apiAnswer.Amount("Quantity"),UnitCost=apiAnswer.Amount("UnitCost"),
				ProcNum=apiAnswer.Number("ProcNum"),PatNum=apiAnswer.Number("PatNum"),SupplyOrderItemNum=apiAnswer.Number("SupplyOrderItemNum"),DispSupplyNum=apiAnswer.Number("DispSupplyNum"),
				UserNum=apiAnswer.Number("UserNum"),DateTimeEntry=apiAnswer.Moment("DateTimeEntry"),Reason=apiAnswer.Text("Reason"),
				SupplyCountLineNum=apiAnswer.Number("SupplyCountLineNum") };
			ApiAnswer? patient=apiAnswer.PartOrNull("Patient");
			ApiAnswer? order=apiAnswer.PartOrNull("Order");
			return new SupplyMovement { SupplyLedger=supplyLedger,
				PatientName=supplyLedger.PatNum==0 ? "" : patient==null ? supplyLedger.PatNum.ToString() : Patients.GetNameLF(patient.Text("LName"),patient.Text("FName"),patient.Text("Preferred"),patient.Text("MiddleI")),
				IsOrderGone=supplyLedger.SupplyOrderItemNum!=0 && order==null,DateOrderPlaced=order?.Date("DatePlaced")??DateTime.MinValue };
		}

		private static SupplyStockToShow? GetStockDirect(long supplyNum,bool hasMovements) {
			Supply? supply=Supplies.GetSupply(supplyNum);
			if(supply==null) {
				return null;
			}
			SupplyStockToShow supplyStockToShow=new SupplyStockToShow { Supply=supply,Setting=SupplySettings.GetForSupply(supplyNum),QtyWithoutLot=SupplyLedgers.GetSumWithoutLot(supplyNum),
				ListLots=SupplyLots.GetForSupply(supplyNum,isEmptyIncluded:true) };
			if(!hasMovements) {
				return supplyStockToShow;
			}
			List<SupplyLedger> listSupplyLedgers=SupplyLedgers.GetForSupply(supplyNum);
			Dictionary<long,string> dictPatNames=Patients.GetPatientNames(listSupplyLedgers.Select(x => x.PatNum).Where(x => x!=0).Distinct().ToList());
			Dictionary<long,SupplyOrder?> dictOrders=new Dictionary<long,SupplyOrder?>();//read once per item
			foreach(SupplyLedger supplyLedger in listSupplyLedgers) {
				SupplyMovement supplyMovement=new SupplyMovement { SupplyLedger=supplyLedger };
				if(supplyLedger.PatNum!=0) {
					supplyMovement.PatientName=dictPatNames.TryGetValue(supplyLedger.PatNum,out string? name) ? name : supplyLedger.PatNum.ToString();
				}
				if(supplyLedger.SupplyOrderItemNum!=0) {
					if(!dictOrders.TryGetValue(supplyLedger.SupplyOrderItemNum,out SupplyOrder? supplyOrder)) {
						SupplyOrderItem? supplyOrderItem=SupplyOrderItems.SelectOne(supplyLedger.SupplyOrderItemNum);
						supplyOrder=supplyOrderItem==null ? null : SupplyOrders.GetOne(supplyOrderItem.SupplyOrderNum);
						dictOrders.Add(supplyLedger.SupplyOrderItemNum,supplyOrder);
					}
					supplyMovement.IsOrderGone=supplyOrder==null;
					supplyMovement.DateOrderPlaced=supplyOrder==null || supplyOrder.IsPending() ? DateTime.MinValue : supplyOrder.DatePlaced;
				}
				supplyStockToShow.ListMovements.Add(supplyMovement);
			}
			return supplyStockToShow;
		}
		#endregion Stock

		#region Stock count
		///<summary>With hasLines its lines and what their supplies and those of supplyNums are counted in, for the window that counts; else what Supply Inventory says of it.</summary>
		public static SupplyCountToShow GetCountOpen(bool hasLines,IEnumerable<long>? supplyNums=null) {
			Meth.NoCheckMiddleTierRole();
			List<long> listSupplyNums=(supplyNums??Enumerable.Empty<long>()).Distinct().ToList();
			if(!ApiRouting.IsReadRouted(ApiArea.Supplies)) {
				return GetCountOpenDirect(hasLines,listSupplyNums);
			}
			SupplyCountToShow? supplyCountToShow=null;
			for(int i=0;i==0 || i<listSupplyNums.Count;i+=ApiTransport.ValuesPerCall) {//as a rule one
				ApiAnswer apiAnswer=ApiAnswer.Send(ApiOperations.GetSupplyCountOpen,null,("Parts",hasLines ? "Lines" : null),
					("SupplyNums",hasLines ? ApiAnswer.ToText(listSupplyNums.Skip(i).Take(ApiTransport.ValuesPerCall)) : null));
				supplyCountToShow??=ToCount(apiAnswer,hasLines);
				if(!hasLines) {
					break;
				}
				foreach(ApiAnswer supply in apiAnswer.Parts("Supplies")) {
					Supply supplyRow=supply.Part("Supply").Row<Supply>();
					supplyCountToShow.Add(supplyRow,supply.Parts("Rows").Select(x => new SupplyCountLine { SupplyNum=supplyRow.SupplyNum,SupplyLotNum=x.Number("SupplyLotNum"),LotNumber=x.Text("LotNumber"),
						DateExpiry=x.Date("DateExpiry"),QtyProgram=Math.Round(x.Amount("QtyProgram"),2) }).ToList());
				}
			}
			return supplyCountToShow!;
		}

		private static SupplyCountToShow ToCount(ApiAnswer apiAnswer,bool hasLines) {
			ApiAnswer? count=apiAnswer.PartOrNull("Count");
			SupplyCountToShow supplyCountToShow=new SupplyCountToShow();
			if(count!=null) {
				supplyCountToShow.Count=new SupplyCount { SupplyCountNum=count.Number("SupplyCountNum"),UserNum=count.Number("UserNum"),DateTimeEntry=count.Moment("DateTimeEntry"),
					CountStatus=SetupListCalls.ToEnum<SupplyCountStatus>(count.Text("CountStatus"),count.OperationId,"CountStatus"),UserNumClosed=count.Number("UserNumClosed"),DateTimeClosed=count.Moment("DateTimeClosed"),
					Reason=count.Text("Reason") };
				supplyCountToShow.Description=InventoryTracking.GetCountDescription(supplyCountToShow.Count,apiAnswer.Number("CountLines"),apiAnswer.YesNo("IsPostStopped"));
			}
			if(hasLines) {
				supplyCountToShow.ListLines=apiAnswer.Parts("Lines").Select(x => new SupplyCountLine { SupplyCountLineNum=x.Number("SupplyCountLineNum"),SupplyCountNum=x.Number("SupplyCountNum"),
					SupplyNum=x.Number("SupplyNum"),SupplyLotNum=x.Number("SupplyLotNum"),LotNumber=x.Text("LotNumber"),DateExpiry=x.Date("DateExpiry"),QtyProgram=x.Amount("QtyProgram"),
					QtyCounted=x.Amount("QtyCounted"),QtyPosted=x.Amount("QtyPosted"),UserNum=x.Number("UserNum"),DateTimeEntry=x.Moment("DateTimeEntry") }).ToList();
			}
			return supplyCountToShow;
		}

		private static SupplyCountToShow GetCountOpenDirect(bool hasLines,List<long> listSupplyNums) {
			SupplyCountToShow supplyCountToShow=new SupplyCountToShow { Count=SupplyCounts.GetOpen() };
			if(!hasLines) {
				supplyCountToShow.Description=InventoryTracking.GetCountDescription(supplyCountToShow.Count);
				return supplyCountToShow;
			}
			if(supplyCountToShow.Count!=null) {
				if(supplyCountToShow.Count.CountStatus==SupplyCountStatus.Posting) {//else the window doesn't say it
					supplyCountToShow.Description=InventoryTracking.GetCountDescription(supplyCountToShow.Count);
				}
				supplyCountToShow.ListLines=InventoryTracking.GetSavedCountLines(supplyCountToShow.Count.SupplyCountNum);
			}
			foreach(Supply supply in Supplies.GetMany(supplyCountToShow.ListLines.Select(x => x.SupplyNum).Union(listSupplyNums).ToList())) {
				supplyCountToShow.Add(supply,null);
			}
			return supplyCountToShow;
		}
		#endregion Stock count

		#region Materials of procedures
		///<summary>For Materials Used, and for the implant lots that Edit Procedure names.</summary>
		public static SupplyMaterialsToShow GetMaterials(List<long> listProcNums) {
			Meth.NoCheckMiddleTierRole();
			SupplyMaterialsToShow supplyMaterialsToShow=new SupplyMaterialsToShow();
			if(listProcNums.Count==0) {
				return supplyMaterialsToShow;
			}
			if(!ApiRouting.IsReadRouted(ApiArea.Supplies)) {
				return GetMaterialsDirect(listProcNums);
			}
			ApiAnswer apiAnswer=ApiAnswer.Send(ApiOperations.GetSupplyMaterials,null,("ProcNums",ApiAnswer.ToText(listProcNums)));
			foreach(ApiAnswer proc in apiAnswer.Parts("Procs")) {
				long procNum=proc.Number("ProcNum");
				supplyMaterialsToShow.ListProcedures.Add(new Procedure { ProcNum=procNum,PatNum=proc.Number("PatNum"),ProcDate=proc.Date("ProcDate"),CodeNum=proc.Number("CodeNum"),ToothNum=proc.Text("ToothNum"),
					ProcStatus=SetupListCalls.ToEnum<ProcStat>(proc.Text("ProcStatus"),proc.OperationId,"ProcStatus") });
				if(proc.YesNo("IsAwaiting")) {
					supplyMaterialsToShow.ListProcNumsAwaiting.Add(procNum);
				}
				supplyMaterialsToShow.ListHeld.AddRange(proc.Parts("Held").Select(x => new SupplyUsageLine(procNum,x.Number("SupplyNum"),x.Number("SupplyLotNum"),Math.Round(x.Amount("Quantity"),2))));
				supplyMaterialsToShow.ListDefaults.AddRange(proc.Parts("Defaults").Select(x => new SupplyUsageLine(procNum,x.Number("SupplyNum"),x.Text("Lot")=="Auto" ? -1 : x.Number("SupplyLotNum"),
					Math.Round(x.Amount("Quantity"),2))));
			}
			Dictionary<long,SupplySetting> dictSettings=new Dictionary<long,SupplySetting>();
			foreach(ApiAnswer supply in apiAnswer.Parts("Supplies")) {
				supplyMaterialsToShow.ListSupplies.Add(supply.Row<Supply>());
				AddSetting(supply,dictSettings);
			}
			supplyMaterialsToShow.ListSettings=dictSettings.Values.ToList();
			supplyMaterialsToShow.ListLots=apiAnswer.Rows<SupplyLot>("Lots");
			return supplyMaterialsToShow;
		}

		private static SupplyMaterialsToShow GetMaterialsDirect(List<long> listProcNums) {
			SupplyMaterialsToShow supplyMaterialsToShow=new SupplyMaterialsToShow();
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNums,false);
			supplyMaterialsToShow.ListProcedures=listProcNums.Distinct().Select(x => listProcedures.Find(y => y.ProcNum==x)).Where(x => x!=null).ToList()!;
			supplyMaterialsToShow.ListProcNumsAwaiting=SupplyProcPendings.GetForProcs(listProcNums).Select(x => x.ProcNum).ToList();
			supplyMaterialsToShow.ListHeld=InventoryTracking.GetProcMaterials(listProcNums);
			supplyMaterialsToShow.ListDefaults=InventoryTracking.GetDefaultMaterials(supplyMaterialsToShow.ListProcedures.FindAll(x => supplyMaterialsToShow.ListProcNumsAwaiting.Contains(x.ProcNum)),isLotAuto:true);
			List<long> listSupplyNums=supplyMaterialsToShow.ListHeld.Concat(supplyMaterialsToShow.ListDefaults).Select(x => x.SupplyNum).Distinct().ToList();
			supplyMaterialsToShow.ListSupplies=Supplies.GetMany(listSupplyNums);
			supplyMaterialsToShow.ListLots=SupplyLots.GetForSupplies(listSupplyNums,isEmptyIncluded:true);
			supplyMaterialsToShow.ListSettings=SupplySettings.GetForSupplies(listSupplyNums);
			return supplyMaterialsToShow;
		}

		///<summary>SupplyProcPendings.GetTableAll. A procedure whose patient is gone has an empty name.</summary>
		internal static DataTable GetTableAwaiting() {
			DataTable table=MakeTable(("SupplyProcPendingNum",typeof(long)),("ProcNum",typeof(long)),("PatNum",typeof(long)),("DateTimeEntry",typeof(DateTime)),("UserNum",typeof(long)),("ProcDate",typeof(DateTime)),
				("ToothNum",typeof(string)),("Surf",typeof(string)),("ProcCode",typeof(string)),("Descript",typeof(string)),("LName",typeof(string)),("FName",typeof(string)));
			foreach(ApiAnswer x in ApiAnswerPages.Read(ApiOperations.ListSupplyProcPendingsShown,x => (x.Number("SupplyProcPendingNum"),0)).Items) {
				table.Rows.Add(x.Number("SupplyProcPendingNum"),x.Number("ProcNum"),x.Number("PatNum"),x.Moment("DateTimeEntry"),x.Number("UserNum"),x.Date("ProcDate"),x.Text("ToothNum"),x.Text("Surf"),
					x.Text("ProcCode"),x.Text("Descript"),x.Text("LName"),x.Text("FName"));
			}
			return table;
		}
		#endregion Materials of procedures

		#region The dispensary
		///<summary>DispSupplies.RefreshDispensary.</summary>
		internal static DataTable GetTableDispensed(long provNum) {
			DataTable table=MakeTable(("Descript",typeof(string)),("DateDispensed",typeof(DateTime)),("DispQuantity",typeof(float)),("Note",typeof(string)));
			if(provNum==0) {
				return table;
			}
			foreach(ApiAnswer x in ApiAnswerPages.Read(ApiOperations.ListDispSuppliesShown,x => (x.Number("DispSupplyNum"),0),null,("ProvNum",ApiAnswer.ToText(provNum))).Items) {
				table.Rows.Add(x.Text("Descript"),x.Date("DateDispensed"),(float)x.Amount("DispQuantity"),x.Text("Note"));
			}
			return table;
		}

		///<summary>The columns that the program's own query of this table has.</summary>
		internal static DataTable MakeTable(params (string name,Type type)[] arrayColumns) {
			DataTable table=new DataTable();
			foreach((string name,Type type) in arrayColumns) {
				table.Columns.Add(name,type);
			}
			return table;
		}
		#endregion The dispensary
	}

	///<summary>The filters of listSupplies and listSupplyOrders that the generated ones leave out, as they are no plain comparison of an indexed column.</summary>
	internal sealed class SupplyScanFilter:ApiRowFilter<Supply> {
		private readonly string _code;

		internal SupplyScanFilter(string code) {
			_code=code;
		}

		public override void Fill(ApiRowQuery apiRowQuery) {
			apiRowQuery.Add("Scan",_code,minLength:1,maxLength:SupplyReads.TEXT_LENGTH_MAX);
		}
	}

	internal sealed class SupplyOrdersFilter:ApiRowFilter<SupplyOrder> {
		private readonly long _supplierNum;
		private readonly bool _isReceivedIncluded;

		internal SupplyOrdersFilter(long supplierNum,bool isReceivedIncluded) {
			_supplierNum=supplierNum;
			_isReceivedIncluded=isReceivedIncluded;
		}

		public override void Fill(ApiRowQuery apiRowQuery) {
			apiRowQuery.Add("SupplierNum",_supplierNum>0 ? _supplierNum : (long?)null);
			apiRowQuery.Add("Received",_isReceivedIncluded ? (bool?)null : false);
		}
	}
}
