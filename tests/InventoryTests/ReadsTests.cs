// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): what the windows of supplies read, from the database as before: the lists of one day in the order they were written, the sign-in of suppliers in its two
// windows only, and Supply Orders with an item or a supplier that somebody else has deleted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;

namespace InventoryTests {
	[TestClass]
	public class ReadsTests {
		private readonly List<string> _listShown=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			InvDb.Begin();
			SetupListsL.ActionShowOverride=_listShown.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			SetupListsL.ActionShowOverride=null;
		}

		[TestMethod]
		public void OrdersItemsAndNeededSupplies_OfOneDay_AreInTheOrderOfTheirNumbers() {
			DateTime date=new DateTime(2020,1,6);
			DataCore.NonQ("INSERT INTO supplyneeded (SupplyNeededNum,DateAdded,Description) VALUES (900003,'2020-01-06','c'),(900001,'2020-01-06','a'),(900002,'2020-01-06','b')");
			Assert.AreEqual("a,b,c",string.Join(",",SupplyNeededs.CreateObjects().Where(x => x.DateAdded==date).Select(x => x.Description)));
			DataCore.NonQ("INSERT INTO supplyorder (SupplyOrderNum,SupplierNum,DatePlaced,Note,DateReceived) VALUES (900003,777,'2020-01-06','','0001-01-01'),(900001,777,'2020-01-06','','2020-02-01'),"
				+"(900002,777,'2020-01-06','','0001-01-01')");
			Assert.AreEqual("900001,900002,900003",string.Join(",",SupplyOrders.GetList(777).Select(x => x.SupplyOrderNum)));
			Assert.AreEqual("900002,900003",string.Join(",",SupplyOrders.GetList(777,isReceivedIncluded:false).Select(x => x.SupplyOrderNum)));
		}

		[TestMethod]
		public void Supplies_WithNoSupplierChosen_AreNone() {
			Supply supply=InvData.Supply();
			Def def=new Def { Category=DefCat.SupplyCats,ItemName="Synthetic category of the list",ItemValue="" };
			Defs.Insert(def);
			DataCore.NonQ("UPDATE supply SET Category="+POut.Long(def.DefNum)+" WHERE SupplyNum="+POut.Long(supply.SupplyNum));
			Assert.AreEqual(0,Supplies.GetList(new List<long>(),true,"",null).Count);
			Assert.AreEqual(1,Supplies.GetList(null,true,"",null).Count(x => x.SupplyNum==supply.SupplyNum));
		}

		[TestMethod]
		public void SupplierSignIn_IsReadByItsTwoWindowsOnly_AndThePasswordByEditSupplierAlone() {
			Supplier supplier=new Supplier { Name="Synthetic Supply "+InvData.Next(),Phone="",CustomerId="",Website="",UserName="example",Password="not-a-secret",Note="" };
			Suppliers.Insert(supplier);
			Assert.AreEqual("",Suppliers.GetAll().Single(x => x.SupplierNum==supplier.SupplierNum).Password);
			Supplier supplierInList=Suppliers.GetAllWithSignIn().Single(x => x.SupplierNum==supplier.SupplierNum);
			Assert.AreEqual("example",supplierInList.UserName);
			Assert.AreEqual("",supplierInList.Password);
			Assert.AreEqual("not-a-secret",Suppliers.GetOneWithSignIn(supplier.SupplierNum).Password);
			string folder=Path.GetDirectoryName(InvDb.FindRepoFile("OpenDental.Local.slnf"));
			List<string> listFiles=new[] { "OpenPmsDental","OpenPmsDentalBusiness","CodeBase" }.SelectMany(x => Directory.EnumerateFiles(Path.Combine(folder,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar) && File.ReadAllText(x) is string source && (source.Contains("GetAllWithSignIn(") || source.Contains("GetOneWithSignIn("))).Select(Path.GetFileName).OrderBy(x => x).ToList();
			Assert.AreEqual("FormSuppliers.cs, Suppliers.cs",string.Join(", ",listFiles));
		}

		[TestMethod]
		public void ImplantLots_OfAProcedure_AndItsMaterials_AreTheSameAsBefore() {
			Supply supplyImplant=InvData.Supply(isLotTracked:true,isImplant:true);
			Supply supplyPlain=InvData.Supply(onHand:10);
			SupplyLot supplyLot=InvData.Lot(supplyImplant,"IMP"+InvData.Next(),DateTime.Today.AddMonths(9),2);
			Procedure procedure=InvData.SetStatus(InvData.Proc(InvData.Patient(),InvData.Code((supplyImplant,1),(supplyPlain,2))),ProcStat.C);
			SupplyMaterialsToShow supplyMaterialsToShow=SupplyReads.GetMaterials(new List<long> { procedure.ProcNum });
			Assert.AreEqual(procedure.ProcNum,supplyMaterialsToShow.ListProcNumsAwaiting.Single());
			CollectionAssert.AreEquivalent(new[] { supplyImplant.SupplyNum,supplyPlain.SupplyNum },supplyMaterialsToShow.ListDefaults.Select(x => x.SupplyNum).ToList());
			CollectionAssert.AreEquivalent(new[] { supplyImplant.SupplyNum,supplyPlain.SupplyNum },supplyMaterialsToShow.ListSupplies.Select(x => x.SupplyNum).ToList());
			Assert.AreEqual("",MaterialsUsedL.GetImplantLotText(supplyMaterialsToShow));
			InventoryTracking.ConfirmMaterials(new List<long> { procedure.ProcNum },new List<SupplyUsageLine> { new SupplyUsageLine(procedure.ProcNum,supplyImplant.SupplyNum,supplyLot.SupplyLotNum,1) });
			supplyMaterialsToShow=SupplyReads.GetMaterials(new List<long> { procedure.ProcNum });
			Assert.AreEqual(0,supplyMaterialsToShow.ListProcNumsAwaiting.Count);
			StringAssert.Contains(MaterialsUsedL.GetImplantLotText(supplyMaterialsToShow),supplyLot.LotNumber);
		}

		///<summary>Both ended in an unhandled error: Edit Order Item was opened for a row that is gone, and the heading of the printed order asked for the supplier's name.</summary>
		[TestMethod]
		public void SupplyOrders_WithAnItemOrASupplierThatIsGone_SaysSo_AndPrints() {
			Supply supply=InvData.Supply();
			Def def=new Def { Category=DefCat.SupplyCats,ItemName="Synthetic category",ItemValue="" };
			Defs.Insert(def);
			Defs.RefreshCache();
			DataCore.NonQ("UPDATE supply SET Category="+POut.Long(def.DefNum)+" WHERE SupplyNum="+POut.Long(supply.SupplyNum));
			SupplyOrderItem supplyOrderItem=InvData.Order((supply,2,1.5)).Single();
			DataCore.NonQ("UPDATE supplyorder SET SupplierNum=888888 WHERE SupplyOrderNum="+POut.Long(supplyOrderItem.SupplyOrderNum));
			WindowTests.RunSta(() => {
				using FormSupplyOrders formSupplyOrders=new FormSupplyOrders();
				WindowTests.InvokePrivate(formSupplyOrders,"FormSupplyOrders_Load",formSupplyOrders,EventArgs.Empty);
				List<SupplyOrder> listSupplyOrders=WindowTests.GetPrivate<List<SupplyOrder>>(formSupplyOrders,"_listSupplyOrders");
				WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridOrders").SetSelected(listSupplyOrders.FindIndex(x => x.SupplyOrderNum==supplyOrderItem.SupplyOrderNum),true);
				WindowTests.InvokePrivate(formSupplyOrders,"FillGridOrderItem",true);
				Assert.AreEqual(1,WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridItems").ListGridRows.Count);
				Assert.AreEqual("pending|"+new DateTime(2020,1,6).ToShortDateString(),WindowTests.InvokePrivate(formSupplyOrders,"GetDateText",new SupplyOrder { DatePlaced=new DateTime(2500,1,1) })
					+"|"+WindowTests.InvokePrivate(formSupplyOrders,"GetDateText",new SupplyOrder { DatePlaced=new DateTime(2020,1,6) }));
				Assert.AreEqual("Supplies order printed",((PrintedItem)WindowTests.InvokePrivate(formSupplyOrders,"GetPrintedItem",new SupplyOrder { DatePlaced=new DateTime(2500,1,1) })).GetWords(),"the Audit Trail");
				using Bitmap bitmap=new Bitmap(850,1100);
				System.Drawing.Printing.PrintPageEventArgs printPageEventArgs=new System.Drawing.Printing.PrintPageEventArgs(Graphics.FromImage(bitmap),new Rectangle(50,50,750,1000),new Rectangle(0,0,850,1100),
					new System.Drawing.Printing.PageSettings());
				WindowTests.InvokePrivate(formSupplyOrders,"pd2_PrintPage",formSupplyOrders,printPageEventArgs);
				Assert.IsFalse(printPageEventArgs.HasMorePages);
				DataCore.NonQ("DELETE FROM supplyorderitem WHERE SupplyOrderItemNum="+POut.Long(supplyOrderItem.SupplyOrderItemNum));
				WindowTests.InvokePrivate(formSupplyOrders,"gridOrderItem_CellDoubleClick",formSupplyOrders,new ODGridClickEventArgs(0,0,MouseButtons.Left));
				StringAssert.Contains(_listShown.Single(),"deleted from the order");
				Assert.AreEqual(0,WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridItems").ListGridRows.Count);
			});
		}

		///<summary>Two people work on one order: a quantity typed here wrote back the price that this window had read. And Show Received left the items of an order that is no longer selected.</summary>
		[TestMethod]
		public void SupplyOrders_AQuantityTyped_LeavesAnothersPrice_AndShowReceivedLeavesNoItems() {
			Supply supply=InvData.Supply();
			Def def=new Def { Category=DefCat.SupplyCats,ItemName="Synthetic category of the orders",ItemValue="" };
			Defs.Insert(def);
			Defs.RefreshCache();
			DataCore.NonQ("UPDATE supply SET Category="+POut.Long(def.DefNum)+" WHERE SupplyNum="+POut.Long(supply.SupplyNum));
			SupplyOrderItem supplyOrderItem=InvData.Order((supply,2,1.5)).Single();
			WindowTests.RunSta(() => {
				using FormSupplyOrders formSupplyOrders=new FormSupplyOrders();
				WindowTests.InvokePrivate(formSupplyOrders,"FormSupplyOrders_Load",formSupplyOrders,EventArgs.Empty);
				List<SupplyOrder> listSupplyOrders=WindowTests.GetPrivate<List<SupplyOrder>>(formSupplyOrders,"_listSupplyOrders");
				WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridOrders").SetSelected(listSupplyOrders.FindIndex(x => x.SupplyOrderNum==supplyOrderItem.SupplyOrderNum),true);
				WindowTests.InvokePrivate(formSupplyOrders,"FillGridOrderItem",true);
				GridOD gridItems=WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridItems");
				DataCore.NonQ("UPDATE supplyorderitem SET Price=9 WHERE SupplyOrderItemNum="+POut.Long(supplyOrderItem.SupplyOrderItemNum));//on another computer
				gridItems.ListGridRows[0].Cells[2].Text="4";
				WindowTests.InvokePrivate(formSupplyOrders,"gridItems_CellLeave",formSupplyOrders,new ODGridClickEventArgs(2,0,MouseButtons.Left));
				SupplyOrderItem supplyOrderItemStored=SupplyOrderItems.SelectOne(supplyOrderItem.SupplyOrderItemNum);
				Assert.AreEqual((4,9d),(supplyOrderItemStored.Qty,supplyOrderItemStored.Price));
				Assert.AreEqual(1,gridItems.ListGridRows.Count);
				WindowTests.InvokePrivate(formSupplyOrders,"checkShowReceived_MouseClick",formSupplyOrders,new MouseEventArgs(MouseButtons.Left,1,0,0,0));
				Assert.AreEqual(0,gridItems.ListGridRows.Count);
			});
		}
	}
}
