// The supplies area (docs/specs/api-accounting-time-supplies.md; port note MA-ROUTE-ACCT): supplies, suppliers, orders, what is needed, and the stock with its lots.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class SuppliesActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Supplies and suppliers
			new TrialAction("A supply is added with stock and a reorder level",ArrangeSupplier,x => InSupplies(x,0,form => {
				ChooseSupplier(x,form);
				x.Windows[nameof(FormSupplyEdit)]=formEdit => {
					TypeSupply(formEdit);
					Type(formEdit,"textOnHand","12");
					Type(formEdit,"textReorderLevel","4");
					Press(formEdit,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A supply is added before another one",ArrangeSupplies,x => InSupplies(x,0,form => {
				ChooseSupplier(x,form);
				Select(form,"gridMain",Get<List<Supply>>(form,"_listSupplies").FindIndex(y => y.SupplyNum==x.Keys["second"]));
				x.Windows[nameof(FormSupplyEdit)]=formEdit => {
					TypeSupply(formEdit);
					Get<OpenPmsDental.UI.CheckBox>(formEdit,"checkLotTracked").Checked=true;
					Press(formEdit,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A supply is changed",ArrangeSupplies,x => EditSupply(x,form => {
				Type(form,"textPrice","14.75");
				Type(form,"textLevelDesired","20");
				Type(form,"textBarcode","0001112223334");
				Type(form,"textReorderLevel","6");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A supply gets another stock while tracking is off",ArrangeSupplies,x => EditSupply(x,form => {
				Type(form,"textOnHand","7.5");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A supply is hidden",ArrangeSupplies,x => EditSupply(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A supply nobody used is deleted",x => {
				ArrangeSupplier(x);
				x.Keys["supply"]=AddSupply(x,"Example gauze",0);
			},x => EditSupply(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A supply on an order cannot be deleted",ArrangeOrder,x => EditSupply(x,form => Press(form,"butDelete_Click"))) { ChangesNothing="the window refuses" },
			new TrialAction("A supply moves up in its category",ArrangeInOrder,x => InSupplies(x,x.Keys["second"],form => Press(form,"butUp_Click"))),
			new TrialAction("A supply moves down in its category",ArrangeInOrder,x => InSupplies(x,x.Keys["supply"],form => Press(form,"butDown_Click"))),
			new TrialAction("The quantity to order is typed in the list",ArrangeSupplies,x => InSupplies(x,x.Keys["supply"],form => TypeInList(x,form,7,"3"))),
			new TrialAction("The stock is typed in the list",ArrangeSupplies,x => InSupplies(x,x.Keys["supply"],form => TypeInList(x,form,6,"15"))),
			new TrialAction("A supplier is added",x => { },x => InSuppliers(form => {
				x.Windows[nameof(FormSupplierEdit)]=formEdit => {
					Type(formEdit,"textName","Example Dental Depot");
					Type(formEdit,"textPhone","(503)555-0162");
					Type(formEdit,"textCustomerId","C-77");
					Type(formEdit,"textWebsite","https://shop.example.com");
					Type(formEdit,"textUserName","example-office");
					Type(formEdit,"textPassword","made-up-word");
					Press(formEdit,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			},x)) { Permission=EnumPermType.SupplierEdit },
			new TrialAction("A supplier's phone is changed",ArrangeSupplier,x => EditSupplier(x,form => {
				Type(form,"textPhone","(503)555-0163");
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.SupplierEdit },
			new TrialAction("A supplier's password is looked at",ArrangeSupplier,x => EditSupplier(x,form => Press(form,"butShowPassword_Click"))) { Permission=EnumPermType.SupplierEdit },
			new TrialAction("A supplier without supplies is deleted",ArrangeSupplier,x => EditSupplier(x,form => Press(form,"butDelete_Click"))) { Permission=EnumPermType.SupplierEdit },
			new TrialAction("A supplier with supplies cannot be deleted",ArrangeSupplies,x => EditSupplier(x,form => Press(form,"butDelete_Click"))) { Permission=EnumPermType.SupplierEdit,ChangesNothing="the window refuses" },
			new TrialAction("A needed supply is noted",x => { },x => {
				x.Windows[nameof(FrmSupplyNeededEdit)]=form => {
					Type(form,"textDescription","More gloves, size M");
					Press(form,"butSave_Click");
				};
				InInventory(x,form => Press(form,"butAddNeeded_Click"));
			}),
			new TrialAction("A needed supply is changed",ArrangeNeeded,x => EditNeeded(x,form => {
				Type(form,"textDescription","More gloves, sizes M and L");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A needed supply is taken off the list",ArrangeNeeded,x => EditNeeded(x,form => Press(form,"butDelete_Click"))),
			#endregion Supplies and suppliers

			#region Orders
			new TrialAction("A new order is begun",ArrangeSupplier,x => InOrders(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboSupplier").IsAllSelected=false;
				Get<OpenPmsDental.UI.ComboBox>(form,"comboSupplier").SetSelectedKey<Supplier>(x.Keys["supplier"],y => y.SupplierNum);
				Press(form,"comboSupplier_SelectionChangeCommitted");
				Press(form,"butNewOrder_Click");
			})),
			new TrialAction("Orders are made of the selected supplies",ArrangeSupplies,x => InSupplies(x,x.Keys["supply"],form => {
				Select(form,"gridMain",Get<List<Supply>>(form,"_listSupplies").FindIndex(y => y.SupplyNum==x.Keys["second"]),isMore:true);
				Press(form,"butCreateOrders_Click");
			})),
			new TrialAction("Orders are made of the quantities typed",x => {
				ArrangeSupplies(x);
				DataCore.NonQ("UPDATE supply SET OrderQty=0");
				DataCore.NonQ("UPDATE supply SET OrderQty=5 WHERE SupplyNum IN ("+POut.Long(x.Keys["supply"])+","+POut.Long(x.Keys["second"])+")");
			},x => InSupplies(x,0,form => Press(form,"butCreateOrdersQty_Click"))),
			new TrialAction("A supply is added to an order",ArrangeOrder,x => InOrders(x,form => {
				x.Windows[nameof(FormSupplies)]=formSupplies => {
					Select(formSupplies,"gridMain",Get<List<Supply>>(formSupplies,"_listSupplies").FindIndex(y => y.SupplyNum==x.Keys["second"]));
					Press(formSupplies,"butOK_Click");
				};
				Press(form,"butAddSupply_Click");
			})),
			new TrialAction("The quantity of an ordered item is typed in the list",ArrangeOrder,x => InOrders(x,form => {
				Fill(form,"gridItems","gridItems_CellLeave",0,2,"6");
			})),
			new TrialAction("The price of an ordered item is changed",ArrangeOrder,x => InOrders(x,form => {
				x.Windows[nameof(FormSupplyOrderItemEdit)]=formEdit => {
					Type(formEdit,"textPrice","11.25");
					Press(formEdit,"butSave_Click");
				};
				Press(form,"gridOrderItem_CellDoubleClick",form,Click(0));
			})),
			new TrialAction("An item is taken off an order",ArrangeOrder,x => InOrders(x,form => {
				x.Windows[nameof(FormSupplyOrderItemEdit)]=formEdit => Press(formEdit,"butDelete_Click");
				Press(form,"gridOrderItem_CellDoubleClick",form,Click(0));
			})),
			new TrialAction("An order is placed",ArrangeOrder,x => EditOrder(x,form => {
				Type(form,"textShippingCharge","8.50");
				Type(form,"textNote","By phone.");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An order came, with everything on it",ArrangeOrderPlaced,x => EditOrder(x,form => {
				Press(form,"butToday_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An order is deleted",ArrangeOrder,x => EditOrder(x,form => Press(form,"butDelete_Click"))),
			#endregion Orders

			#region Stock
			new TrialAction("A part of an order is received",ArrangeOrderPlaced,x => Receive(x,form => Fill(form,"gridMain","gridMain_CellLeave",0,4,"2"))),
			new TrialAction("More than was ordered is received, with a lot",x => {
				ArrangeOrderPlaced(x);
				SupplySettings.Upsert(new SupplySetting { SupplyNum=x.Keys["supply"],IsLotTracked=true });
			},x => Receive(x,form => {
				Fill(form,"gridMain","gridMain_CellLeave",0,4,"9");
				Fill(form,"gridMain","gridMain_CellLeave",0,5,"LOT-A1");
				Fill(form,"gridMain","gridMain_CellLeave",0,6,DateTime.Today.AddYears(2).ToShortDateString());
			})),
			new TrialAction("The stock is adjusted with a reason",ArrangeStock,x => InStock(x,form => {
				x.Windows[nameof(FormSupplyAdjust)]=formAdjust => {
					Type(formAdjust,"textChange","-2.5");
					Type(formAdjust,"textReason","Dropped");
					Press(formAdjust,"butSave_Click");
				};
				Press(form,"butAdjust_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.InventoryAdjust },
			new TrialAction("The date of a lot is corrected",ArrangeLot,x => InStock(x,form => {
				int count=0;
				x.Windows[nameof(InputBox)]=formInput => {
					count++;
					if(count==2) {
						InputBoxText(formInput,DateTime.Today.AddYears(1).ToShortDateString());
					}
					Press(formInput,"butOK_Click");
				};
				Press(form,"gridLots_CellDoubleClick",form,Click(0));
			})) { User=TrialUser.Administrator,Permission=EnumPermType.InventoryAdjust },
			new TrialAction("The default materials of a code are set",ArrangeMaterials,x => InMaterials(x,form => Fill(form,"gridMaterials","gridMaterials_CellLeave",0,2,"3"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A default material is taken away",ArrangeMaterials,x => InMaterials(x,form => {
				Get<GridOD>(form,"gridMaterials").SetSelected(new System.Drawing.Point(0,0));//its cells are selected, not its rows
				Press(form,"butRemoveSupply_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The materials of a completed procedure are confirmed",ArrangeAwaiting,x => InAwaiting(x,form => {
				x.Windows[nameof(FormMaterialsUsed)]=formUsed => {
					Fill(formUsed,"gridMain","gridMain_CellLeave",0,2,"2");
					Press(formUsed,"butOK_Click");
				};
				Press(form,"butMaterials_Click");
			})),
			new TrialAction("The materials come from the lot that expires first",x => {
				ArrangeAwaiting(x);
				ReceiveLot(x,"LOT-LATE",DateTime.Today.AddYears(3));
				ReceiveLot(x,"LOT-SOON",DateTime.Today.AddMonths(4));
			},x => InAwaiting(x,form => {
				x.Windows[nameof(FormMaterialsUsed)]=formUsed => Press(formUsed,"butOK_Click");
				Press(form,"butMaterials_Click");
			})),
			new TrialAction("A completed procedure used no materials",ArrangeAwaiting,x => InAwaiting(x,form => Press(form,"butNoMaterials_Click"))),
			new TrialAction("The first supply of a stock count is counted",ArrangeCount,x => InCount(x,form => Fill(form,"gridMain","gridMain_CellLeave",0,4,"9"))),
			new TrialAction("A counted supply is counted again",ArrangeCounted,x => InCount(x,form => Fill(form,"gridMain","gridMain_CellLeave",0,4,"8"))),
			new TrialAction("A line is taken out of a stock count",ArrangeCounted,x => InCount(x,form => Fill(form,"gridMain","gridMain_CellLeave",0,4,""))),
			new TrialAction("A stock count is posted",ArrangeCounted,x => InCount(x,form => {
				Type(form,"textReason","Quarterly count");
				Press(form,"butPost_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.InventoryAdjust },
			new TrialAction("A stock count is discarded",ArrangeCounted,x => InCount(x,form => Press(form,"butDiscard_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.InventoryAdjust },
			new TrialAction("A post of a stock count that stopped is resumed",x => {
				ArrangeCounted(x);
				DataCore.NonQ("UPDATE supplycount SET CountStatus="+POut.Int((int)SupplyCountStatus.Posting)+",UserNumClosed="+POut.Long(Security.CurUser.UserNum)
					+",DateTimeClosed=CURDATE()-INTERVAL 1 DAY WHERE CountStatus="+POut.Int((int)SupplyCountStatus.Open));
			},x => InCount(x,form => x.Say("Rows",Get<GridOD>(form,"gridMain").ListGridRows.Count))),//anybody may count and resume; only posting and discarding ask for a permission
			new TrialAction("The stock is repaired",x => {
				ArrangeLot(x);
				DataCore.NonQ("UPDATE supply SET LevelOnHand=99 WHERE SupplyNum="+POut.Long(x.Keys["supply"]));
				DataCore.NonQ("UPDATE supplylot SET QtyOnHand=77 WHERE SupplyNum="+POut.Long(x.Keys["supply"]));
			},x => InInventory(x,form => Press(form,"menuItemRepairStock_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.InventoryAdjust },
			#endregion Stock

			#region Old rows
			new TrialAction("The price of an old supply is changed",x => { },x => EditSupply(x,form => {
				Type(form,"textPrice","3.25");
				Press(form,"butSave_Click");
			})) { KindsOf="supply" },
			new TrialAction("The website of an old supplier is changed",x => { },x => EditSupplier(x,form => {
				Type(form,"textWebsite","https://old.example.com");
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.SupplierEdit,KindsOf="supplier" },
			new TrialAction("The note of an old order is changed",x => { },x => EditOrder(x,form => {
				Type(form,"textNote","Note of "+x.Kind);
				Press(form,"butSave_Click");
			})) { KindsOf="supplyorder" },
			new TrialAction("An old needed supply is changed",x => { },x => EditNeeded(x,form => {
				Type(form,"textDescription","Text of "+x.Kind);
				Press(form,"butSave_Click");
			})) { KindsOf="supplyneeded" },
			#endregion Old rows
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two adjust the stock of one supply",ArrangeStock,x => InventoryTracking.Adjust(x.Keys["supply"],0,-2,"Dropped"),x => InventoryTracking.Adjust(x.Keys["supply"],0,5,"Found"),x =>
				x.Say("On hand",Supplies.GetSupply(x.Keys["supply"]).LevelOnHand)) { User=TrialUser.Administrator,Permission=EnumPermType.InventoryAdjust },
		};

		#region Rows
		///<summary>Inventory tracking on or off, without its window's log line and grants.</summary>
		private static void SetTracking(bool isOn) {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+POut.String(InventoryTracking.KEY_ENABLED)+"'");
			DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES ('"+POut.String(InventoryTracking.KEY_ENABLED)+"','"+POut.Bool(isOn)+"')");
			ForkSettings.GetTableFromCache(true);
		}

		private static void ArrangeSupplier(TrialContext trialContext) {
			SetTracking(false);
			trialContext.Keys["supplier"]=Suppliers.Insert(new Supplier { Name="Trial Supplier",Phone="(503)555-0164",CustomerId="",Website="",UserName="trial-office",Password="made-up-word",Note="" });
		}

		private static long AddSupply(TrialContext trialContext,string descript,float levelOnHand) {
			long category=Defs.GetDefsForCategory(DefCat.SupplyCats,true).First().DefNum;
			return Supplies.Insert(new Supply { SupplierNum=trialContext.Keys["supplier"],CatalogNumber="T-"+descript.Length,Descript=descript,Category=category,ItemOrder=Supplies.GetLastItemOrder(category)+1,
				LevelDesired=10,Price=12.5,BarCodeOrID="",DispUnitDesc="",LevelOnHand=levelOnHand });
		}

		private static void ArrangeSupplies(TrialContext trialContext) {
			ArrangeSupplier(trialContext);
			trialContext.Keys["supply"]=AddSupply(trialContext,"Example composite",10);
			trialContext.Keys["second"]=AddSupply(trialContext,"Example bonding agent",4);
		}

		///<summary>The places of all supplies are the same on both sides, whatever an action before left (a hidden supply goes to another place there: MA-ROUTE-ACCT 37).</summary>
		private static void ArrangeInOrder(TrialContext trialContext) {
			ArrangeSupplies(trialContext);
			DataCore.NonQ("UPDATE supply INNER JOIN (SELECT SupplyNum,ROW_NUMBER() OVER (PARTITION BY Category ORDER BY SupplyNum)-1 AS Place FROM supply) AS places "
				+"ON places.SupplyNum=supply.SupplyNum SET supply.ItemOrder=places.Place");
		}

		private static void ArrangeStock(TrialContext trialContext) {
			ArrangeSupplies(trialContext);
			SetTracking(true);
		}

		private static void ArrangeNeeded(TrialContext trialContext) {
			trialContext.Keys["supplyneeded"]=SupplyNeededs.Insert(new SupplyNeeded { Description="More gloves",DateAdded=DateTime.Today.AddDays(-3) });
		}

		private static void AddOrder(TrialContext trialContext,DateTime datePlaced) {
			ArrangeSupplies(trialContext);
			trialContext.Keys["supplyorder"]=SupplyOrders.Insert(new SupplyOrder { SupplierNum=trialContext.Keys["supplier"],DatePlaced=datePlaced,Note="",AmountTotal=50 });
			SupplyOrderItems.Insert(new SupplyOrderItem { SupplyOrderNum=trialContext.Keys["supplyorder"],SupplyNum=trialContext.Keys["supply"],Qty=4,Price=12.5 });
		}

		private static void ArrangeOrder(TrialContext trialContext) {
			AddOrder(trialContext,new DateTime(2300,1,1));
		}

		private static void ArrangeOrderPlaced(TrialContext trialContext) {
			AddOrder(trialContext,DateTime.Today.AddDays(-5));
		}

		private static void ReceiveLot(TrialContext trialContext,string lotNumber,DateTime dateExpiry) {
			long supplyOrderNum=SupplyOrders.Insert(new SupplyOrder { SupplierNum=trialContext.Keys["supplier"],DatePlaced=DateTime.Today.AddDays(-5),Note="" });
			long supplyOrderItemNum=SupplyOrderItems.Insert(new SupplyOrderItem { SupplyOrderNum=supplyOrderNum,SupplyNum=trialContext.Keys["supply"],Qty=5,Price=12.5 });
			InventoryTracking.Receive(new List<SupplyReceiveLine> { new SupplyReceiveLine { SupplyOrderItemNum=supplyOrderItemNum,Quantity=5,LotNumber=lotNumber,DateExpiry=dateExpiry } });
		}

		private static void ArrangeLot(TrialContext trialContext) {
			ArrangeSupplies(trialContext);
			SupplySettings.Upsert(new SupplySetting { SupplyNum=trialContext.Keys["supply"],IsLotTracked=true });
			SetTracking(true);
			ReceiveLot(trialContext,"LOT-B2",DateTime.Today.AddMonths(6));
		}

		private static void ArrangeMaterials(TrialContext trialContext) {
			ArrangeSupplies(trialContext);
			trialContext.Keys["code"]=ProcedureCodes.GetCodeNum("D2391");
			SupplyProcCodes.SyncForCode(trialContext.Keys["code"],new List<SupplyProcCode> { new SupplyProcCode { SupplyNum=trialContext.Keys["supply"],Quantity=1 },
				new SupplyProcCode { SupplyNum=trialContext.Keys["second"],Quantity=0.5 } },new List<SupplyProcCode>());
			SetTracking(true);
		}

		///<summary>A completed procedure whose code has default materials, on the list of those that wait.</summary>
		private static void ArrangeAwaiting(TrialContext trialContext) {
			ArrangeMaterials(trialContext);
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.C,"14",200).ProcNum;
			SupplyProcPendings.InsertIfMissing(trialContext.Keys["procedure"],patient.PatNum,Security.CurUser.UserNum);
		}

		private static void ArrangeCount(TrialContext trialContext) {
			ArrangeSupplies(trialContext);
			SetTracking(true);
			//Those of the start as well, which are being posted: nobody can discard them.
			DataCore.NonQ("UPDATE supplycount SET CountStatus="+POut.Int((int)SupplyCountStatus.Discarded)+" WHERE CountStatus IN("+POut.Int((int)SupplyCountStatus.Open)+","
				+POut.Int((int)SupplyCountStatus.Posting)+")");
		}

		private static void ArrangeCounted(TrialContext trialContext) {
			ArrangeCount(trialContext);
			InventoryTracking.SaveCountLine(new SupplyCountLine { SupplyNum=trialContext.Keys["supply"],LotNumber="",QtyProgram=10,QtyCounted=9 },isAdded:false);
		}
		#endregion Rows

		#region Windows
		private static ODGridClickEventArgs Click(int row,int col=0) {
			return new ODGridClickEventArgs(col,row,MouseButtons.Left);
		}

		///<summary>Types into a cell of a list and leaves it.</summary>
		private static void Fill(Form form,string grid,string handler,int row,int col,string text) {
			Get<GridOD>(form,grid).ListGridRows[row].Cells[col].Text=text;
			Press(form,handler,form,Click(row,col));
		}

		private static void Select(Form form,string grid,int index,bool isMore=false) {
			GridOD gridOD=Get<GridOD>(form,grid);
			if(!isMore) {
				gridOD.SetAll(false);
			}
			gridOD.SetSelected(index,true);
		}

		private static void InputBoxText(Form form,string text) {
			Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextBox>().Single().Text=text;
		}

		private static void TypeSupply(Form form) {
			Type(form,"textCatalogNumber","T-100");
			Type(form,"textDescript","Example alginate");
			Type(form,"textPrice","9.95");
			Type(form,"textLevelDesired","10");
		}

		///<summary>The list of supplies, with one selected; 0 for none.</summary>
		private static void InSupplies(TrialContext trialContext,long supplyNum,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplies)]=action;
			using FormSupplies formSupplies=new FormSupplies { SupplyNumShown=supplyNum };
			formSupplies.ShowDialog();
		}

		private static void ChooseSupplier(TrialContext trialContext,Form form) {
			OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(form,"comboSuppliers");
			comboBox.IsAllSelected=false;
			comboBox.SetSelectedKey<Supplier>(trialContext.Keys["supplier"],x => x.SupplierNum);
			Press(form,"comboSupplier_SelectionChangeCommitted");
		}

		private static void TypeInList(TrialContext trialContext,Form form,int col,string text) {
			Get<OpenPmsDental.UI.CheckBox>(form,"checkEnterQty").Checked=true;
			Press(form,"checkEnterQty_Click");
			Fill(form,"gridMain","gridMain_CellLeave",Get<List<Supply>>(form,"_listSupplies").FindIndex(x => x.SupplyNum==trialContext.Keys["supply"]),col,text);
		}

		private static void EditSupply(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyEdit)]=action;
			using FormSupplyEdit formSupplyEdit=new FormSupplyEdit { ListSuppliers=Suppliers.GetAll(),SupplyCur=Supplies.GetSupply(trialContext.Keys["supply"]) };
			trialContext.Say("Closed with",formSupplyEdit.ShowDialog());
		}

		private static void InSuppliers(Action<Form> action,TrialContext trialContext) {
			trialContext.Windows[nameof(FormSuppliers)]=action;
			using FormSuppliers formSuppliers=new FormSuppliers();
			formSuppliers.ShowDialog();
		}

		private static void EditSupplier(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplierEdit)]=action;
			using FormSupplierEdit formSupplierEdit=new FormSupplierEdit { SupplierCur=Suppliers.GetOneWithSignIn(trialContext.Keys["supplier"]) };
			trialContext.Say("Closed with",formSupplierEdit.ShowDialog());
		}

		private static void InInventory(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyInventory)]=action;
			using FormSupplyInventory formSupplyInventory=new FormSupplyInventory();
			formSupplyInventory.ShowDialog();
		}

		private static void EditNeeded(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FrmSupplyNeededEdit)]=action;
			FrmSupplyNeededEdit frmSupplyNeededEdit=new FrmSupplyNeededEdit { SupplyNeededCur=SupplyNeededs.CreateObjects().Single(x => x.SupplyNeededNum==trialContext.Keys["supplyneeded"]) };
			frmSupplyNeededEdit.ShowDialog();
			trialContext.Say("Saved",frmSupplyNeededEdit.IsDialogOK);
		}

		///<summary>The orders, with the action's own one selected, if it has one.</summary>
		private static void InOrders(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyOrders)]=form => {
				if(trialContext.Keys.TryGetValue("supplyorder",out long supplyOrderNum)) {
					Select(form,"gridOrders",Get<List<SupplyOrder>>(form,"_listSupplyOrders").FindIndex(x => x.SupplyOrderNum==supplyOrderNum));
					Press(form,"gridOrder_CellClick",form,Click(0));
				}
				action(form);
			};
			using FormSupplyOrders formSupplyOrders=new FormSupplyOrders();
			formSupplyOrders.ShowDialog();
		}

		private static void EditOrder(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyOrderEdit)]=action;
			using FormSupplyOrderEdit formSupplyOrderEdit=new FormSupplyOrderEdit { ListSuppliersAll=Suppliers.GetAll(),SupplyOrderCur=SupplyOrders.GetOne(trialContext.Keys["supplyorder"]) };
			trialContext.Say("Closed with",formSupplyOrderEdit.ShowDialog());
		}

		private static void Receive(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyReceive)]=form => {
				action(form);
				Press(form,"butPost_Click");
			};
			using FormSupplyReceive formSupplyReceive=new FormSupplyReceive { SupplyOrderNum=trialContext.Keys["supplyorder"] };
			trialContext.Say("Closed with",formSupplyReceive.ShowDialog());
		}

		private static void InStock(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyStock)]=action;
			using FormSupplyStock formSupplyStock=new FormSupplyStock { SupplyNum=trialContext.Keys["supply"] };
			formSupplyStock.ShowDialog();
		}

		private static void InMaterials(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyProcCodes)]=form => {
				Select(form,"gridCodes",Get<GridOD>(form,"gridCodes").ListGridRows.FindIndex(x => (long)x.Tag==trialContext.Keys["code"]));
				Press(form,"gridCodes_CellClick",form,Click(0));
				action(form);
			};
			using FormSupplyProcCodes formSupplyProcCodes=new FormSupplyProcCodes();
			formSupplyProcCodes.ShowDialog();
		}

		private static void InAwaiting(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyProcPendings)]=form => {
				Select(form,"gridMain",Get<GridOD>(form,"gridMain").ListGridRows.FindIndex(x => (long)x.Tag==trialContext.Keys["procedure"]));
				action(form);
			};
			using FormSupplyProcPendings formSupplyProcPendings=new FormSupplyProcPendings();
			formSupplyProcPendings.ShowDialog();
		}

		///<summary>The stock count, whose first row is the action's supply: from the count that is open, or chosen in the list.</summary>
		private static void InCount(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSupplyCount)]=form => {
				if(Get<GridOD>(form,"gridMain").ListGridRows.Count==0) {
					trialContext.Windows[nameof(FormSupplies)]=formSupplies => {
						Select(formSupplies,"gridMain",Get<List<Supply>>(formSupplies,"_listSupplies").FindIndex(x => x.SupplyNum==trialContext.Keys["supply"]));
						Press(formSupplies,"butOK_Click");
					};
					Press(form,"butAdd_Click");
				}
				action(form);
			};
			using FormSupplyCount formSupplyCount=new FormSupplyCount();
			formSupplyCount.ShowDialog();
		}
		#endregion Windows
	}
}
