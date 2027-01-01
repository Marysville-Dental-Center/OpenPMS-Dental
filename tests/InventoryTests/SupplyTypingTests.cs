// What is typed in the lists of Supplies and Supply Orders: a text that is no number was saved as 0, and the search filled the list again while somebody typed in it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace InventoryTests {
	[TestClass]
	public class SupplyTypingTests {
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

		///<summary>A supply in a category, as the lists show it.</summary>
		private static Supply MakeSupply() {
			Supply supply=InvData.Supply();
			Def def=new Def { Category=DefCat.SupplyCats,ItemName="Synthetic category "+InvData.Next(),ItemValue="" };
			Defs.Insert(def);
			Defs.RefreshCache();
			DataCore.NonQ("UPDATE supply SET Category="+POut.Long(def.DefNum)+",OrderQty=5 WHERE SupplyNum="+POut.Long(supply.SupplyNum));
			return supply;
		}

		///<summary>Opens Supplies with "enter quantities" on. The action gets the window, its list and the row of the supply.</summary>
		private static void InSupplies(Supply supply,Action<FormSupplies,GridOD,int> action) {
			WindowTests.RunSta(() => {
				using FormSupplies formSupplies=new FormSupplies();
				WindowTests.InvokePrivate(formSupplies,"FormSupplies_Load",formSupplies,EventArgs.Empty);
				WindowTests.GetPrivate<OpenPmsDental.UI.CheckBox>(formSupplies,"checkEnterQty").Checked=true;
				WindowTests.InvokePrivate(formSupplies,"checkEnterQty_Click",formSupplies,EventArgs.Empty);
				action(formSupplies,WindowTests.GetPrivate<GridOD>(formSupplies,"gridMain"),
					WindowTests.GetPrivate<List<Supply>>(formSupplies,"_listSupplies").FindIndex(x => x.SupplyNum==supply.SupplyNum));
			});
		}

		private static void Leave(Form form,string method,int col,int row) {
			WindowTests.InvokePrivate(form,method,form,new ODGridClickEventArgs(col,row,MouseButtons.Left));
		}

		[TestMethod]
		public void TypedNumbers_AreReadAsBefore_AndAnythingElseIsNone() {
			WindowTests.RunSta(() => {
				Assert.AreEqual((true,0),(TypedNumberL.TryInt(" ",out int number),number));
				Assert.AreEqual((true,12),(TypedNumberL.TryInt(" 12 ",out number),number));
				Assert.AreEqual((true,1234.5d),(TypedNumberL.TryDouble("1,234.50",out double price),price));
				Assert.AreEqual((true,0d),(TypedNumberL.TryDouble("",out price),price));
				Assert.AreEqual((true,2.5f),(TypedNumberL.TryFloat("2.5",out float onHand),onHand));
				foreach(string text in new[] { "1o","3 boxes","NaN" }) {
					Assert.IsFalse(TypedNumberL.TryInt(text,out number),text);
					Assert.IsFalse(TypedNumberL.TryDouble(text,out price),text);
					Assert.IsFalse(TypedNumberL.TryFloat(text,out onHand),text);
				}
				Assert.IsFalse(TypedNumberL.TryInt("2.5",out number));
				Assert.IsFalse(TypedNumberL.TryInt("99999999999",out number));
			});
		}

		[TestMethod]
		public void Supplies_ATextThatIsNoNumber_IsNotSavedAsZero() {
			Supply supply=MakeSupply();
			InSupplies(supply,(formSupplies,grid,row) => {
				foreach((int col,string text) in new[] { (7,"1o"),(6,"many") }) {
					_listShown.Clear();
					string textBefore=grid.ListGridRows[row].Cells[col].Text;
					grid.ListGridRows[row].Cells[col].Text=text;
					Leave(formSupplies,"gridMain_CellLeave",col,row);
					Assert.AreEqual(5,Supplies.GetSupply(supply.SupplyNum).OrderQty);
					StringAssert.Contains(_listShown.Single(),"\""+text+"\"");
					Assert.AreEqual(textBefore,grid.ListGridRows[row].Cells[col].Text,"What is stored is shown again.");
				}
				_listShown.Clear();
				grid.ListGridRows[row].Cells[7].Text="8";
				Leave(formSupplies,"gridMain_CellLeave",7,row);
				Assert.AreEqual(8,Supplies.GetSupply(supply.SupplyNum).OrderQty);
				grid.ListGridRows[row].Cells[7].Text="";
				Leave(formSupplies,"gridMain_CellLeave",7,row);
				Assert.AreEqual(0,Supplies.GetSupply(supply.SupplyNum).OrderQty,"Blank stays 0.");
				Assert.AreEqual(0,_listShown.Count);
			});
		}

		///<summary>The search's timer ran out while somebody typed in a cell already: the list was filled and what was typed was gone.</summary>
		[TestMethod]
		public void Supplies_TheSearch_WaitsWhileSomebodyTypesInTheList() {
			InSupplies(MakeSupply(),(formSupplies,grid,row) => {
				System.Windows.Forms.Timer timer=WindowTests.GetPrivate<System.Windows.Forms.Timer>(formSupplies,"timerFillGrid");
				GridRow gridRow=grid.ListGridRows[row];
				using(System.Windows.Forms.TextBox textBox=new System.Windows.Forms.TextBox()) {//as the box of a cell
					grid.Controls.Add(textBox);
					WindowTests.InvokePrivate(formSupplies,"timerFillGrid_Tick",formSupplies,EventArgs.Empty);
					Assert.AreSame(gridRow,grid.ListGridRows[row]);
					Assert.IsTrue(timer.Enabled,"It is tried again.");
				}
				WindowTests.InvokePrivate(formSupplies,"timerFillGrid_Tick",formSupplies,EventArgs.Empty);
				Assert.AreNotSame(gridRow,grid.ListGridRows[row]);
				Assert.IsFalse(timer.Enabled);
			});
		}

		[TestMethod]
		public void SupplyOrders_ATextThatIsNoNumber_IsNotSavedAsZero() {
			SupplyOrderItem supplyOrderItem=InvData.Order((MakeSupply(),2,1.5)).Single();
			WindowTests.RunSta(() => {
				using FormSupplyOrders formSupplyOrders=new FormSupplyOrders();
				WindowTests.InvokePrivate(formSupplyOrders,"FormSupplyOrders_Load",formSupplyOrders,EventArgs.Empty);
				List<SupplyOrder> listSupplyOrders=WindowTests.GetPrivate<List<SupplyOrder>>(formSupplyOrders,"_listSupplyOrders");
				WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridOrders").SetSelected(listSupplyOrders.FindIndex(x => x.SupplyOrderNum==supplyOrderItem.SupplyOrderNum),true);
				WindowTests.InvokePrivate(formSupplyOrders,"FillGridOrderItem",true);
				GridOD gridItems=WindowTests.GetPrivate<GridOD>(formSupplyOrders,"gridItems");
				foreach((int col,string text) in new[] { (2,"2 boxes"),(3,"1.5o") }) {
					_listShown.Clear();
					string textBefore=gridItems.ListGridRows[0].Cells[col].Text;
					gridItems.ListGridRows[0].Cells[col].Text=text;
					Leave(formSupplyOrders,"gridItems_CellLeave",col,0);
					SupplyOrderItem supplyOrderItemStored=SupplyOrderItems.SelectOne(supplyOrderItem.SupplyOrderItemNum);
					Assert.AreEqual((2,1.5d),(supplyOrderItemStored.Qty,supplyOrderItemStored.Price));
					StringAssert.Contains(_listShown.Single(),"\""+text+"\"");
					Assert.AreEqual(textBefore,gridItems.ListGridRows[0].Cells[col].Text);
				}
			});
		}
	}
}
