using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.SuppliesArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class SupplyOrders {
		/*///<summary>Gets all SupplyOrders for one supplier, ordered by date.</summary>
		public static List<SupplyOrder> CreateObjects(long supplierNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyOrder>>(MethodBase.GetCurrentMethod(),supplierNum);
			}
			string command="SELECT * FROM supplyorder "
				+"WHERE SupplierNum="+POut.Long(supplierNum)
				+" ORDER BY DatePlaced";
			return Crud.SupplyOrderCrud.SelectMany(command);
		}

		
		///<summary>Gets all SupplyOrders, ordered by date.</summary>
		public static List<SupplyOrder> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyOrder>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM supplyorder ORDER BY DatePlaced";
			return Crud.SupplyOrderCrud.SelectMany(command);
		}*/

		///<summary>Use supplierNum=0 for all suppliers.</summary>
		public static List<SupplyOrder> GetList(long supplierNum,bool isReceivedIncluded=true) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyOrder>>(MethodBase.GetCurrentMethod(),supplierNum,isReceivedIncluded);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return Api.Rows.ApiRows.List(new SupplyOrdersFilter(supplierNum,isReceivedIncluded)).ConvertAll(x => SupplyReads.ToOrder(x)).OrderBy(x => x.DatePlaced).ThenBy(x => x.SupplyOrderNum).ToList();
			}
			string command="SELECT * FROM supplyorder WHERE TRUE ";
			if(supplierNum>0){
				command+="AND SupplierNum="+POut.Long(supplierNum)+" ";
			}
			if(!isReceivedIncluded) {
				command+="AND DateReceived<"+POut.Date(new DateTime(1880,1,1))+" ";
			}
			command+="ORDER BY DatePlaced,SupplyOrderNum";
			return Crud.SupplyOrderCrud.SelectMany(command);
		}

		///<summary>One order, or null.</summary>
		public static SupplyOrder GetOne(long supplyOrderNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SupplyOrder>(MethodBase.GetCurrentMethod(),supplyOrderNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return SupplyReads.ToOrder(Api.Rows.ApiRows.Get<SupplyOrder>(supplyOrderNum));
			}
			return Crud.SupplyOrderCrud.SelectOne(supplyOrderNum);
		}

		///<summary></summary>
		public static long Insert(SupplyOrder supplyOrder) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				supplyOrder.SupplyOrderNum=Meth.GetLong(MethodBase.GetCurrentMethod(),supplyOrder);
				return supplyOrder.SupplyOrderNum;
			}
			SupplyCalls.CheckDirect("SupplyOrders.Insert");//routed, SupplySaves.CreateOrder and CreateOrders
			return Crud.SupplyOrderCrud.Insert(supplyOrder);
		}

		///<summary></summary>
		public static void Update(SupplyOrder supplyOrder) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyOrder);
				return;
			}
			SupplyCalls.CheckDirect("SupplyOrders.Update");//routed, SupplySaves.UpdateOrder
			Crud.SupplyOrderCrud.Update(supplyOrder);
		}

		///<summary>No need to surround with try-catch.  Also deletes supplyOrderItems.</summary>
		public static void DeleteObject(SupplyOrder supplyOrder){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyOrder);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplyCalls.Area.DeleteRow<SupplyOrder>(supplyOrder.SupplyOrderNum);
				return;
			}
			//validate that not already in use-no
			//delete associated orderItems
			string command="DELETE FROM supplyorderitem WHERE SupplyOrderNum="+POut.Long(supplyOrder.SupplyOrderNum);
			Db.NonQ(command);
			Crud.SupplyOrderCrud.Delete(supplyOrder.SupplyOrderNum);
		}

		//Retotals all items attached to order and updates AmountTotal.
		public static SupplyOrder UpdateOrderPrice(long orderNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SupplyOrder>(MethodBase.GetCurrentMethod(),orderNum);	
			}
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT: the API wrote it with the item
				return GetOne(orderNum);
			}
			string command="SELECT SUM(Qty*Price) FROM supplyorderitem WHERE SupplyOrderNum="+orderNum;
			double amountTotal=PIn.Double(Db.GetScalar(command));
			command="SELECT * FROM supplyorder WHERE SupplyOrderNum="+orderNum;
			SupplyOrder supplyOrder=Crud.SupplyOrderCrud.SelectOne(command);
			supplyOrder.AmountTotal=amountTotal;
			SupplyOrders.Update(supplyOrder);
			return supplyOrder;
		}
	}

	


	


}









