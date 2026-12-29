using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Reflection;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Suppliers {
		///<summary>Gets all Suppliers, by name, without their passwords; through the OpenPMS API without UserName too, which no list of it has.</summary>
		public static List<Supplier> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Supplier>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//READS-SETUP
				return ApiRows.List<Supplier>().OrderBy(x => x.Name,DatabaseText.Comparer).ToList();
			}
			return GetAllWithSignIn();
		}

		///<summary>For the Suppliers window alone: with UserName, and never with Password. Through the OpenPMS API Password is null where one is kept.</summary>
		public static List<Supplier> GetAllWithSignIn() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Supplier>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return SupplyReads.GetSuppliersShown();
			}
			string command="SELECT SupplierNum,Name,Phone,CustomerId,Website,UserName,'' AS Password,Note FROM supplier ORDER BY Name,SupplierNum";
			return Crud.SupplierCrud.SelectMany(command);
		}

		///<summary>For Edit Supplier alone, opened from the Suppliers window: with UserName and Password. Through the OpenPMS API Password is null where one is kept: only ShowPassword answers it. Null when it
		///is gone.</summary>
		public static Supplier GetOneWithSignIn(long supplierNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Supplier>(MethodBase.GetCurrentMethod(),supplierNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return SupplyReads.GetSuppliersShown().Find(x => x.SupplierNum==supplierNum);
			}
			return Crud.SupplierCrud.SelectOne(supplierNum);
		}

		///<summary>Gets one Supplier by num.</summary>
		public static Supplier GetOne(long supplierNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Supplier>(MethodBase.GetCurrentMethod(),supplierNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//READS-SETUP
				return ApiRows.Get<Supplier>(supplierNum);
			}
			return Crud.SupplierCrud.SelectOne(supplierNum);
		}

		///<summary></summary>
		public static long Insert(Supplier supplier) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				supplier.SupplierNum=Meth.GetLong(MethodBase.GetCurrentMethod(),supplier);
				return supplier.SupplierNum;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.SaveSupplier(supplier,null);
				return supplier.SupplierNum;
			}
			return Crud.SupplierCrud.Insert(supplier);
		}

		///<summary></summary>
		public static void Update(Supplier supplier) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplier);
				return;
			}
			SupplyCalls.CheckDirect("Suppliers.Update");//routed, SupplySaves.SaveSupplier
			Crud.SupplierCrud.Update(supplier);
		}

		///<summary>The password kept for the supplier's website, for someone who asks to see it: each look is in the Audit Trail (owner, 2026-12-24), the line first. Blank, without a
		///line, when none is kept. passwordLoaded: as the window has it, null for one that is kept and was not read (GetOneWithSignIn).</summary>
		public static string ShowPassword(long supplierNum,string passwordLoaded) {
			Meth.NoCheckMiddleTierRole();
			if(passwordLoaded=="") {
				return "";
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT: with its line
				return SupplySaves.ShowPassword(supplierNum);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.SupplierEdit,0,"Supplier #"+supplierNum+": website password shown.");
			return passwordLoaded;
		}

		///<summary>Surround with try-catch.</summary>
		public static void DeleteObject(Supplier supplier){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplier);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.DeleteSupplier(supplier.SupplierNum);
				return;
			}
			//validate that not already in use.
			string command="SELECT COUNT(*) FROM supplyorder WHERE SupplierNum="+POut.Long(supplier.SupplierNum);
			int count=PIn.Int(Db.GetCount(command));
			if(count>0) {
				throw new ApplicationException(Lans.g("Supplies","Supplier is already in use on an order. Not allowed to delete."));
			}
			command="SELECT COUNT(*) FROM supply WHERE SupplierNum="+POut.Long(supplier.SupplierNum);
			count=PIn.Int(Db.GetCount(command));
			if(count>0) {
				throw new ApplicationException(Lans.g("Supplies","Supplier is already in use on a supply. Not allowed to delete."));
			}
			Crud.SupplierCrud.Delete(supplier.SupplierNum);
		}

		public static string GetName(List<Supplier> listSuppliers,long supplierNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<listSuppliers.Count;i++){
				if(listSuppliers[i].SupplierNum==supplierNum){
					return listSuppliers[i].Name;
				}
			}
			return "";
		}
	}

	


	


}