using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Supplies {
		///<summary>Gets all Supplies, ordered by category and itemOrder.  Use listCategories=null to indicate all not hidden.  Use listSupplierNums=null to indicate all suppliers.</summary>
		public static List<Supply> GetList(List<long> listSupplierNums,bool showHidden,string textFind,List<long> listCategories) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Supply>>(MethodBase.GetCurrentMethod(),listSupplierNums,showHidden,textFind,listCategories);
			}
			if(listSupplierNums!=null && listSupplierNums.Count==0) {
				return new List<Supply>();//none is chosen
			}
			string command="SELECT supply.* "
				+"FROM supply,definition "
				+"WHERE definition.DefNum=supply.Category ";
			if(listSupplierNums!=null){
				command+="AND SupplierNum IN ("+String.Join(",",listSupplierNums.ConvertAll(x=>x.ToString()))+") ";
			}
			if(!showHidden){
				command+="AND supply.IsHidden=0 ";
			}
			if(textFind!=""){
				command+="AND (supply.Descript LIKE '%"+POut.String(textFind)+"%' "
					+"OR supply.CatalogNumber LIKE '%"+POut.String(textFind)+"%' "
					+"OR supply.BarCodeOrID LIKE '%"+POut.String(textFind)+"%' "//Inventory tracking: a scan in the search box finds the supply.
					+")";
			}
			if(listCategories!=null && listCategories.Count>0){
				command+="AND supply.Category IN ("+String.Join(",",listCategories.ConvertAll(x=>x.ToString()))+") ";
			}
			command+="ORDER BY definition.ItemOrder,supply.Category,supply.ItemOrder,supply.SupplyNum";//two with one place: the same each time
			return Crud.SupplyCrud.SelectMany(command);
		}

		///<Summary>Gets one supply from the database.  Used for display in SupplyOrderItemEdit window.</Summary>
		public static Supply GetSupply(long supplyNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Supply>(MethodBase.GetCurrentMethod(),supplyNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return Api.Rows.ApiRows.Get<Supply>(supplyNum);
			}
			return Crud.SupplyCrud.SelectOne(supplyNum);
		}

		///<summary>Supplies by key, in no particular order. Hidden supplies included.</summary>
		public static List<Supply> GetMany(List<long> listSupplyNums) {
			if(listSupplyNums.IsNullOrEmpty()) {
				return new List<Supply>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Supply>>(MethodBase.GetCurrentMethod(),listSupplyNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//READS-SETUP
				return ApiRows.GetMany<Supply>(listSupplyNums);
			}
			return Crud.SupplyCrud.SelectMany("SELECT * FROM supply WHERE SupplyNum IN("+string.Join(",",listSupplyNums.Select(x => POut.Long(x)))+")");
		}

		///<summary>Inventory tracking: the supplies a barcode scan names. A scan is matched against BarCodeOrID (exactly, ignoring case and blanks
		///around it); when no supply has that barcode, against CatalogNumber. Supplies that are not hidden come first. Empty for a blank code.</summary>
		public static List<Supply> GetByScan(string code) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Supply>>(MethodBase.GetCurrentMethod(),code);
			}
			code=(code??"").Trim();
			if(code=="") {
				return new List<Supply>();
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return code.Length>SupplyReads.TEXT_LENGTH_MAX ? new List<Supply>() : Api.Rows.ApiRows.List(new SupplyScanFilter(code));//no supply has a longer one
			}
			List<Supply> listSupplies=Crud.SupplyCrud.SelectMany("SELECT * FROM supply WHERE TRIM(BarCodeOrID)='"+POut.String(code)+"' "
				+"ORDER BY IsHidden,SupplyNum");
			if(listSupplies.Count==0) {
				listSupplies=Crud.SupplyCrud.SelectMany("SELECT * FROM supply WHERE TRIM(CatalogNumber)='"+POut.String(code)+"' ORDER BY IsHidden,SupplyNum");
			}
			return listSupplies;
		}

		///<summary>Inserts the supply with LevelOnHand 0. A typed LevelOnHand becomes an opening stock ledger row (inventory tracking), so the stock
		///always equals the sum of the ledger.</summary>
		public static long Insert(Supply supply){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				supply.SupplyNum=Meth.GetLong(MethodBase.GetCurrentMethod(),supply);
				return supply.SupplyNum;
			}
			SupplyCalls.CheckDirect("Supplies.Insert");//routed, SupplySaves.Save
			if(!InventoryTracking.IsInstalled()) {//A database without the inventory tables: as before.
				return Crud.SupplyCrud.Insert(supply);
			}
			double qtyOpening=Math.Round(supply.LevelOnHand,2);
			supply.LevelOnHand=0;
			Crud.SupplyCrud.Insert(supply);
			if(qtyOpening!=0) {
				SupplyLedger supplyLedger=new SupplyLedger();
				supplyLedger.SupplyNum=supply.SupplyNum;
				supplyLedger.LedgerType=SupplyLedgerType.Opening;
				supplyLedger.Quantity=qtyOpening;
				supplyLedger.UnitCost=supply.Price;
				supplyLedger.Reason=InventoryTracking.REASON_OPENING;
				SupplyLedgers.InsertMany(new List<SupplyLedger> { supplyLedger });
				supply.LevelOnHand=(float)qtyOpening;
			}
			return supply.SupplyNum;
		}

		///<summary>Never writes LevelOnHand (ExcludeFromUpdate): stock changes only through the stock ledger.</summary>
		public static void Update(Supply supply) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supply);
				return;
			}
			SupplyCalls.CheckDirect("Supplies.Update");//routed, SupplySaves.Save, or what changed (AreaCalls.SaveRow)
			Crud.SupplyCrud.Update(supply);
		}

		///<summary>Surround with try-catch.  Handles ItemOrders below this supply.</summary>
		public static void DeleteObject(Supply supply){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supply);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.DeleteSupply(supply.SupplyNum);
				return;
			}
			//validate that not already in use.
			string command="SELECT COUNT(*) FROM supplyorderitem WHERE SupplyNum="+POut.Long(supply.SupplyNum);
			int count=PIn.Int(Db.GetCount(command));
			if(count>0){
				throw new ApplicationException(Lans.g("Supplies","Supply is already in use on an order. Not allowed to delete."));
			}
			if(InventoryTracking.IsInstalled()) {
				//Inventory tracking: a supply with receipts, uses, counts or dispensing keeps its history and is hidden instead (throws).
				SupplyLedgers.DeleteForSupplyWithoutHistory(supply.SupplyNum);
				SupplyLots.DeleteForSupply(supply.SupplyNum);
				SupplySettings.DeleteForSupply(supply.SupplyNum);
				SupplyProcCodes.DeleteForSupply(supply.SupplyNum);
			}
			Crud.SupplyCrud.Delete(supply.SupplyNum);
			command="UPDATE supply SET ItemOrder=(ItemOrder-1) WHERE Category="+POut.Long(supply.Category)+" AND ItemOrder>"+POut.Int(supply.ItemOrder);
			Db.NonQ(command);
		}

		///<summary>Up or Down: the supplies, next to each other in the list, trade places with supplyOther, the one shown above or below them. The whole category gets its
		///places, hidden supplies too, whose order among the others stays. listShown: the list they are moved in.</summary>
		public static void MoveGroup(List<Supply> listShown,List<Supply> listSupplies,Supply supplyOther,bool isUp) {
			Meth.NoCheckMiddleTierRole();
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT
				SupplySaves.Move(listShown,listSupplies.ConvertAll(x => x.SupplyNum),supplyOther.SupplyNum,isUp);
				return;
			}
			List<Supply> listSuppliesCat=GetList(null,true,"",new List<long> { supplyOther.Category });
			Supply supply=listSuppliesCat.Find(x => x.SupplyNum==supplyOther.SupplyNum);
			if(supply==null) {
				return;//deleted meanwhile
			}
			listSuppliesCat.Remove(supply);
			List<long> listSupplyNums=listSupplies.ConvertAll(x => x.SupplyNum);
			int index=isUp ? listSuppliesCat.FindLastIndex(x => listSupplyNums.Contains(x.SupplyNum))+1 : listSuppliesCat.FindIndex(x => listSupplyNums.Contains(x.SupplyNum));
			listSuppliesCat.Insert(Math.Max(index,0),supply);
			SetOrder(listSuppliesCat);
		}

		///<summary>The place of a supply that was just added: before supplyNumBefore, where that one is in its category, else the one it was stored with.</summary>
		public static void PlaceNew(Supply supplyNew,long supplyNumBefore) {
			Meth.NoCheckMiddleTierRole();
			SupplyCalls.CheckDirect("Supplies.PlaceNew");//routed, SupplySaves.Save
			List<Supply> listSuppliesCat=GetList(null,true,"",new List<long> { supplyNew.Category });
			Supply supply=listSuppliesCat.Find(x => x.SupplyNum==supplyNew.SupplyNum);
			if(supply==null || !listSuppliesCat.Exists(x => x.SupplyNum==supplyNumBefore)) {
				OrderAddOneGreater(supplyNew.ItemOrder,supplyNew.Category,supplyNew.SupplyNum);
				return;
			}
			listSuppliesCat.Remove(supply);
			listSuppliesCat.Insert(listSuppliesCat.FindIndex(x => x.SupplyNum==supplyNumBefore),supply);
			SetOrder(listSuppliesCat);
		}

		private static void SetOrder(List<Supply> listSuppliesCat) {
			Meth.NoCheckMiddleTierRole();
			ListOrder.Number(listSuppliesCat,x => x.ItemOrder,(supply,place) => {
				supply.ItemOrder=place;
				Update(supply);
			});
		}

		///<summary>Uses single query to add one to each supply.ItemOrder that has an itemOrder >= than specified.</summary>
		public static void OrderAddOneGreater(int itemOrder,long category,long supplyNumExclude){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),itemOrder,category,supplyNumExclude);
				return;
			}
			string command="UPDATE supply SET ItemOrder=(ItemOrder+1) "
				+"WHERE ItemOrder >= "+POut.Int(itemOrder)
				+" AND Category="+POut.Long(category)
				+" AND SupplyNum !="+POut.Long(supplyNumExclude);
			Db.NonQ(command);
		}

		///<summary>Gets the last ItemOrder for a category.  -1 if none in that category yet.</summary>
		public static int GetLastItemOrder(long category){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),category);
			}
			string command="SELECT MAX(ItemOrder) FROM supply "
				+"WHERE Category="+POut.Long(category);
			string result=Db.GetScalar(command);
			if(result==""){
				return -1;
			}
			return PIn.Int(result);
		}
	}
}