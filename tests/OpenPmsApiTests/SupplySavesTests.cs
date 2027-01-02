// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, sections 4 and 11): supplies, their orders and their stock through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SupplySavesTests {
		private AreaKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Supplies);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.Supply MakeSupply() {
			return new B.Supply { SupplyNum=41,SupplierNum=5,Category=3,Descript="Gloves",Price=12.5,LevelOnHand=4,OrderQty=2,ItemOrder=7 };
		}

		private static B.SupplySetting MakeSetting() {
			return new B.SupplySetting { ReorderLevel=2.5,IsLotTracked=true };
		}

		#region Supplies and suppliers
		private void ServeSave() {
			_kit.Api.Serve(ApiOperations.SaveSupply,call => new JsonObject { ["Supply"]=new JsonObject { ["SupplyNum"]=41 },["Settings"]=null },
				call => call.Body["SupplyNum"]==null ? "" : "/supplies/41");
		}

		[TestMethod]
		public void ANewSupply_WithItsStock_Settings_AndPlace_IsOneSave() {
			ServeSave();
			B.Supply supply=MakeSupply();
			supply.SupplyNum=0;
			SupplySaves.Save(supply,null,4.257f,MakeSetting(),null,supplyNumBefore:9);
			Assert.AreEqual(41,supply.SupplyNum);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("5 Gloves 4.26 9",body["SupplierNum"]+" "+body["Descript"]+" "+body["LevelOnHand"]+" "+body["InsertBefore"]);
			ClinicalKit.AssertJson("{\"ReorderLevel\":2.5,\"IsLotTracked\":true,\"IsImplant\":false}",JsonNode.Parse(body["Settings"]!.ToJsonString()));
			Assert.IsFalse(body.ContainsKey("SupplyNum") || body.ContainsKey("ItemOrder"),"The API gives both.");
			CollectionAssert.AreEqual(new[] { "POST /supplies/Save" },_kit.TakeRequests());
		}

		[TestMethod]
		public void AStoredSupply_SendsWhatChanged_AndIsRefusedWhenItChangedElsewhere() {
			ServeSave();
			B.Supply supplyOld=MakeSupply();
			string path=_kit.Store(supplyOld);
			B.Supply supply=supplyOld.Copy();
			supply.Price=13;
			supply.IsHidden=true;
			supply.ItemOrder=0;
			_kit.Api.Documents[path]["LevelOnHand"]=1;//a delivery or a use meanwhile is no change of the supply
			SupplySaves.Save(supply,supplyOld,null,MakeSetting(),MakeSetting(),0);
			CollectionAssert.AreEquivalent(new[] { "SupplyNum","Price","IsHidden" },_kit.GetBody().Select(x => x.Key).ToList());
			CollectionAssert.AreEqual(new[] { "GET /supplies/41","POST /supplies/Save" },_kit.TakeRequests());
			_kit.Api.Documents[path]["Descript"]="Gloves, large";
			supply.Price=14;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => SupplySaves.Save(supply,supplyOld,null,MakeSetting(),MakeSetting(),0));
		}

		///<summary>LOST-CHANGES: the reorder level, lot tracking and the mark of an implant were sent with every save as the window had loaded them, and what somebody else had set meanwhile was gone.</summary>
		[TestMethod]
		public void ASettingThatSomebodyElseChanged_IsNotLost() {
			ServeSave();
			B.Supply supplyOld=MakeSupply();
			_kit.Store(supplyOld);
			void StoreSetting(B.SupplySetting? supplySetting) {
				JsonObject jsonObjectSupply=_kit.Api.Documents["/supplies/41"].DeepClone().AsObject();
				jsonObjectSupply["Settings"]=supplySetting==null ? null : new JsonObject { ["SupplySettingNum"]=91,["SupplyNum"]=41,["ReorderLevel"]=supplySetting.ReorderLevel,
					["IsLotTracked"]=supplySetting.IsLotTracked,["IsImplant"]=supplySetting.IsImplant };
				_kit.Api.Documents["/supplies/41/Stock"]=new JsonObject { ["Supply"]=jsonObjectSupply };
			}
			B.Supply supply=supplyOld.Copy();
			supply.Price=13;
			B.SupplySetting supplySetting=MakeSetting();
			supplySetting.ReorderLevel=6;
			//Another setting of the same supply: it stays, as only what was changed here is sent.
			StoreSetting(new B.SupplySetting { ReorderLevel=2.5,IsLotTracked=true,IsImplant=true });
			SupplySaves.Save(supply,supplyOld,null,supplySetting,MakeSetting(),0);
			ClinicalKit.AssertJson("{\"ReorderLevel\":6}",_kit.GetBody()["Settings"]);
			CollectionAssert.AreEqual(new[] { "GET /supplies/41","GET /supplies/41/Stock?Limit=0","POST /supplies/Save" },_kit.TakeRequests());
			//The same one, to something else; also where all were at their defaults again.
			foreach(B.SupplySetting? supplySettingTheirs in new[] { new B.SupplySetting { ReorderLevel=9,IsLotTracked=true },null }) {
				StoreSetting(supplySettingTheirs);
				supply.Price++;
				StringAssert.StartsWith(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => SupplySaves.Save(supply,supplyOld,null,supplySetting,MakeSetting(),0)).Message,
					"This supply was changed on another computer.");
				Assert.IsFalse(_kit.TakeRequests().Any(x => x.StartsWith("POST",StringComparison.Ordinal)),"Nothing was sent.");
			}
			//The same one, to the same.
			StoreSetting(supplySetting);
			SupplySaves.Save(supply,supplyOld,null,supplySetting,MakeSetting(),0);
			ClinicalKit.AssertJson("{\"ReorderLevel\":6}",_kit.GetBody()["Settings"]);
		}

		///<summary>A save without an answer, then one more change of the same: the first is this window's own.</summary>
		[TestMethod]
		public void ASetting_AfterALostAnswer_AndOneMoreChange_IsNotTakenForSomebodyElses() {
			B.Supply supplyOld=MakeSupply();
			string path=_kit.Store(supplyOld);
			JsonObject settings=new JsonObject { ["SupplySettingNum"]=91,["SupplyNum"]=41,["ReorderLevel"]=2.5,["IsLotTracked"]=true,["IsImplant"]=false };
			void Store() {
				JsonObject jsonObjectSupply=_kit.Api.Documents[path].DeepClone().AsObject();
				jsonObjectSupply["Settings"]=settings.DeepClone();
				_kit.Api.Documents["/supplies/41/Stock"]=new JsonObject { ["Supply"]=jsonObjectSupply };
			}
			_kit.Api.Serve(ApiOperations.SaveSupply,call => {
				JsonObject jsonObjectSupply=_kit.Api.Documents[path].DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => x.Key!="Settings")) {
					jsonObjectSupply[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				_kit.Api.Documents[path]=jsonObjectSupply;
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body["Settings"]!.AsObject()) {
					settings[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				Store();
				return new JsonObject { ["Supply"]=jsonObjectSupply.DeepClone(),["Settings"]=settings.DeepClone() };
			},call => path);
			Store();
			B.Supply supply=supplyOld.Copy();
			supply.Price=13;
			B.SupplySetting supplySetting=MakeSetting();
			supplySetting.ReorderLevel=6;
			_kit.Api.CountAnswersToLose=100;
			Assert.Throws<ApiException>(() => SupplySaves.Save(supply,supplyOld,null,supplySetting,MakeSetting(),0));
			_kit.Api.CountAnswersToLose=0;
			supply.Price=14;
			supplySetting.ReorderLevel=7;
			SupplySaves.Save(supply,supplyOld,null,supplySetting,MakeSetting(),0);
			Assert.AreEqual(7,(double)settings["ReorderLevel"]!);
			Assert.AreEqual(14,(double)_kit.Api.Documents[path]["Price"]!);
		}

		///<summary>Each look is asked of the API, which writes its line first; none without a password.</summary>
		[TestMethod]
		public void ASuppliersPassword_IsAnsweredByTheApi_ForEachLook() {
			_kit.Api.Serve(ApiOperations.ShowSupplierPassword,call => new JsonObject { ["Password"]="synthetic" });
			Assert.AreEqual("synthetic",B.Suppliers.ShowPassword(6,"synthetic"));
			Assert.AreEqual("synthetic",B.Suppliers.ShowPassword(6,"synthetic"));
			Assert.AreEqual("",B.Suppliers.ShowPassword(6,""));
			CollectionAssert.AreEqual(new[] { "POST /suppliers/6/ShowPassword","POST /suppliers/6/ShowPassword" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.ShowSupplierPassword,call => throw new FakeSetupListsApi.Refusal(409,"no_password","No password is kept."));
			Assert.AreEqual("no_password",Assert.Throws<ApiException>(() => B.Suppliers.ShowPassword(6,"synthetic")).Code);
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("synthetic")),"The password is in no log.");
		}

		[TestMethod]
		public void ASupplyOrSupplierInUse_IsRefusedInTheProgramsWords() {
			_kit.Store(MakeSupply());
			_kit.Api.Serve(ApiRowTables.Get<B.Supply>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"stock_history","In use"),call => "/supplies/41");
			StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => B.Supplies.DeleteObject(MakeSupply())).Message,"Hide it instead");
			_kit.Api.Serve(ApiRowTables.Get<B.Supply>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use",x => x["references"]=new JsonArray(
				new JsonObject { ["kind"]="SupplyOrder",["num"]=3,["text"]="order 3" })),call => "/supplies/41");
			StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => B.Supplies.DeleteObject(MakeSupply())).Message,"already in use on an order");
			//As the service answers: one code for both, without the records, and the reason in its words.
			_kit.Store(new B.Supplier { SupplierNum=6,Name="Example Dental Supply" });
			foreach(string text in new[] { "Supply is already in use on an order. Not allowed to delete.","Supply has stock history (receipts, uses, counts or dispensing). Hide it instead." }) {
				_kit.Api.Serve(ApiRowTables.Get<B.Supply>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use",text),call => "/supplies/41");
				Assert.AreEqual(text,Assert.ThrowsExactly<ApplicationException>(() => B.Supplies.DeleteObject(MakeSupply())).Message);
			}
			foreach(string text in new[] { "Supplier is already in use on an order. Not allowed to delete.","Supplier is already in use on a supply. Not allowed to delete." }) {
				_kit.Api.Serve(ApiRowTables.Get<B.Supplier>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use",text),call => "/suppliers/6");
				Assert.AreEqual(text,Assert.ThrowsExactly<ApplicationException>(() => SupplySaves.DeleteSupplier(6)).Message);
			}
			//With the kinds of record that use it: they count, not the words.
			foreach((string kind,string text) in new[] { ("SupplyOrderItem","Supply is already in use on an order. Not allowed to delete."),("SupplyLedger","Supply has stock history (receipts, uses, counts or dispensing). Hide it instead."),
				("SupplyOrder","Supplier is already in use on an order. Not allowed to delete."),("Supply","Supplier is already in use on a supply. Not allowed to delete.") })
			{
				ApiOperation apiOperation=text.StartsWith("Supplier ",StringComparison.Ordinal) ? ApiRowTables.Get<B.Supplier>().Delete! : ApiRowTables.Get<B.Supply>().Delete!;
				_kit.Api.Serve(apiOperation,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use",x => x["UsedBy"]=new JsonArray(new JsonObject { ["Kind"]=kind,["Count"]=2 })),
					call => kind=="SupplyOrder" || kind=="Supply" ? "/suppliers/6" : "/supplies/41");
				Assert.AreEqual(text,Assert.ThrowsExactly<ApplicationException>(() => {
					if(apiOperation==ApiRowTables.Get<B.Supplier>().Delete) {
						SupplySaves.DeleteSupplier(6);
					}
					else {
						B.Supplies.DeleteObject(MakeSupply());
					}
				}).Message);
			}
			//Any other refusal is itself.
			_kit.Api.Serve(ApiRowTables.Get<B.Supply>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"record_busy","The record is being written"),call => "/supplies/41");
			Assert.AreEqual("record_busy",Assert.ThrowsExactly<ApiException>(() => B.Supplies.DeleteObject(MakeSupply())).Code);
		}

		///<summary>The sign-in to its website is sent only when it changed, and nothing that is read back has it.</summary>
		[TestMethod]
		public void ASupplier_KeepsItsSignIn_AndSendsAChangedOne() {
			B.Supplier supplierOld=new B.Supplier { SupplierNum=6,Name="Example Dental Supply",UserName="example",Password="synthetic" };
			string path=_kit.Store(supplierOld);
			_kit.Api.Serve(ApiRowTables.Get<B.Supplier>().Update!,call => _kit.Api.Documents[path].DeepClone(),call => path);
			B.Supplier supplier=new B.Supplier { SupplierNum=6,Name="Example Dental Supply",UserName="example",Password="synthetic",Note="Closed on Fridays" };
			SupplySaves.SaveSupplier(supplier,supplierOld);
			ClinicalKit.AssertJson("{\"Note\":\"Closed on Fridays\"}",_kit.GetBody());
			supplier.Note="";
			supplier.Password="synthetic2";
			SupplySaves.SaveSupplier(supplier,supplierOld);
			ClinicalKit.AssertJson("{\"Password\":\"synthetic2\"}",_kit.GetBody());
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("synthetic2")));
			_kit.TakeRequests();
			SupplySaves.SaveSupplier(supplierOld,supplierOld);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A server that compares what was read wants each old row with its number (it refused them all without): in their order, and in the request alone.</summary>
		[TestMethod]
		public void Materials_TheRowsAsTheyWereRead_HaveTheirNumbers() {
			B.SupplyProcCode Make(long supplyProcCodeNum,long supplyNum,double quantity) => new B.SupplyProcCode { SupplyProcCodeNum=supplyProcCodeNum,CodeNum=77,SupplyNum=supplyNum,Quantity=quantity };
			_kit.Api.Serve(ApiOperations.ReplaceSupplyProcCodes,call => new JsonObject { ["Items"]=new JsonArray() });
			try {
				ChangedWhole.FuncIsAsReadComparedOverride=() => true;
				SupplySaves.ReplaceMaterials(77,new List<B.SupplyProcCode> { Make(5,41,3),Make(6,42,2) },new List<B.SupplyProcCode> { Make(5,41,1),Make(6,42,2) },
					() => new List<B.SupplyProcCode> { Make(5,41,1),Make(6,42,2) });
				ClinicalKit.AssertJson("{\"CodeNum\":77,\"Items\":[{\"SupplyNum\":41,\"Quantity\":3},{\"SupplyNum\":42,\"Quantity\":2}],"
					+"\"ItemsOld\":[{\"SupplyNum\":41,\"Quantity\":1,\"SupplyProcCodeNum\":5},{\"SupplyNum\":42,\"Quantity\":2,\"SupplyProcCodeNum\":6}]}",_kit.GetBody());
			}
			finally {
				ChangedWhole.FuncIsAsReadComparedOverride=null;
			}
		}

		[TestMethod]
		public void Places_Materials_NeededSupplies() {
			_kit.Api.Serve(ApiOperations.MoveSupplies,call => null);
			B.Supplies.MoveGroup(new List<B.Supply>(),new List<B.Supply> { MakeSupply() },new B.Supply { SupplyNum=40,Category=3 },isUp:true);
			ClinicalKit.AssertJson("{\"SupplyNums\":[41],\"SupplyNumPast\":40,\"Direction\":\"Up\"}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.ReplaceSupplyProcCodes,call => new JsonObject { ["Items"]=new JsonArray() });
			B.SupplyProcCode Make(long supplyNum,double quantity) => new B.SupplyProcCode { SupplyNum=supplyNum,Quantity=quantity };
			SupplySaves.ReplaceMaterials(77,new List<B.SupplyProcCode> { Make(41,1.5) },new List<B.SupplyProcCode>(),() => new List<B.SupplyProcCode>());
			ClinicalKit.AssertJson("{\"CodeNum\":77,\"Items\":[{\"SupplyNum\":41,\"Quantity\":1.5}]}",JsonNode.Parse(_kit.GetBody().ToJsonString().Replace("1.50","1.5")));
			SupplySaves.ReplaceMaterials(77,new List<B.SupplyProcCode>(),new List<B.SupplyProcCode> { Make(41,1.5) },() => new List<B.SupplyProcCode> { Make(41,1.5) });
			ClinicalKit.AssertJson("{\"CodeNum\":77,\"Items\":[]}",_kit.GetBody());
			//one was added there and one here; and the same quantity changed by both is asked about once
			List<B.SupplyProcCode> listShown=new List<B.SupplyProcCode> { Make(41,1) };
			SupplySaves.ReplaceMaterials(77,new List<B.SupplyProcCode> { Make(41,1),Make(43,2) },listShown,() => new List<B.SupplyProcCode> { Make(41,1),Make(42,3) });
			ClinicalKit.AssertJson("{\"CodeNum\":77,\"Items\":[{\"SupplyNum\":41,\"Quantity\":1},{\"SupplyNum\":42,\"Quantity\":3},{\"SupplyNum\":43,\"Quantity\":2}]}",_kit.GetBody());
			void Save() => SupplySaves.ReplaceMaterials(77,new List<B.SupplyProcCode> { Make(41,5) },listShown,() => new List<B.SupplyProcCode> { Make(41,4) });
			Assert.ThrowsExactly<ApiFieldsChangedException>(Save).Accept();
			Assert.AreEqual(4.0,listShown.Single().Quantity);
			Save();
			ClinicalKit.AssertJson("{\"CodeNum\":77,\"Items\":[{\"SupplyNum\":41,\"Quantity\":5}]}",_kit.GetBody());
			_kit.TakeRequests();
			B.SupplyNeeded supplyNeeded=new B.SupplyNeeded { Description="Masks",DateAdded=new DateTime(2026,3,4) };
			B.SupplyNeededs.Insert(supplyNeeded);
			B.SupplyNeeded supplyNeededOld=OpenPmsDental.SetupListsL.Copy(supplyNeeded);
			supplyNeeded.Description="Masks, blue";
			B.SupplyNeededs.Update(supplyNeeded,supplyNeededOld);
			B.SupplyNeededs.DeleteObject(supplyNeeded);
			string row="/supplyneededs/"+supplyNeeded.SupplyNeededNum;
			CollectionAssert.AreEqual(new[] { "POST /supplyneededs","GET "+row,"PUT "+row,"GET "+row,"DELETE "+row },_kit.TakeRequests());
		}
		#endregion Supplies and suppliers

		#region Orders
		///<summary>A button pressed again after an answer that never came is the same save: no second order, no second step.</summary>
		[TestMethod]
		public void OrdersAndPlaces_AgainAfterNoAnswer_AreTheSameSave() {
			object saved=new object();
			List<B.Supply> listShown=new List<B.Supply>();
			_kit.Api.Serve(ApiOperations.CreateSupplyOrders,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["SupplyOrderNum"]=8 }) });
			_kit.Api.Serve(ApiRowTables.Get<B.SupplyOrder>().Create!,call => ClinicalKit.ToJson(new B.SupplyOrder { SupplyOrderNum=9,SupplierNum=5,Note="" }));
			_kit.Api.Serve(ApiOperations.MoveSupplies,call => null);
			foreach(Action action in new Action[] {
				() => SupplySaves.CreateOrders(saved,new List<long> { 41,42 },isFromOrderQty:false),
				() => SupplySaves.CreateOrder(saved,5),
				() => B.Supplies.MoveGroup(listShown,new List<B.Supply> { MakeSupply() },new B.Supply { SupplyNum=40,Category=3 },isUp:true) })
			{
				_kit.TakeRequests();
				int countBefore=GetKeys().Count;
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"unavailable","Away");
				Assert.Throws<ApiException>(action);
				action();
				List<string> listKeys=GetKeys().Skip(countBefore).ToList();
				Assert.IsGreaterThan(1,listKeys.Count);
				Assert.AreEqual(1,listKeys.Distinct().Count());
				action();
				Assert.AreEqual(2,GetKeys().Skip(countBefore).Distinct().Count(),"Pressed once more after it was saved.");
			}
			List<string> GetKeys() {
				return _kit.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")).ToList();
			}
		}

		///<summary>"Not placed" is no date there, and a date after 2200 here.</summary>
		[TestMethod]
		public void AnOrder_ThatIsPlaced_SendsItsDate_AndMarksItsItems() {
			_kit.Api.Documents["/supplyorders/8"]=ClinicalKit.ToJson(new B.SupplyOrder { SupplyOrderNum=8,SupplierNum=5,AmountTotal=30,Note="" });
			_kit.Api.Serve(ApiRowTables.Get<B.SupplyOrder>().Update!,call => _kit.Api.Documents["/supplyorders/8"].DeepClone(),call => "/supplyorders/8");
			B.SupplyOrder supplyOrderOld=new B.SupplyOrder { SupplyOrderNum=8,SupplierNum=5,AmountTotal=30,Note="",DatePlaced=new DateTime(2500,1,1) };
			B.SupplyOrder supplyOrder=supplyOrderOld.Copy();
			SupplySaves.UpdateOrder(supplyOrder,supplyOrderOld,isMarkingItems:false);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			supplyOrder.DatePlaced=new DateTime(2026,3,4);
			supplyOrder.UserNum=7;
			supplyOrder.DateReceived=new DateTime(2026,3,6);
			SupplySaves.UpdateOrder(supplyOrder,supplyOrderOld,isMarkingItems:true);
			ClinicalKit.AssertJson("{\"DatePlaced\":\"2026-03-04\",\"UserNum\":7,\"DateReceived\":\"2026-03-06\",\"MarkItemsReceived\":true}",_kit.GetBody());
			_kit.Api.Documents["/supplyorders/8"]["DatePlaced"]="2026-03-04";
			supplyOrderOld.DatePlaced=new DateTime(2026,3,4);
			supplyOrder=supplyOrderOld.Copy();
			supplyOrder.DatePlaced=new DateTime(2300,1,1);
			SupplySaves.UpdateOrder(supplyOrder,supplyOrderOld,isMarkingItems:false);
			ClinicalKit.AssertJson("{\"DatePlaced\":null}",_kit.GetBody());
		}

		///<summary>An order from Create Orders has the user who made it. Who places it is always sent, also when it is that user, or nobody, for the API takes whoever saves it otherwise.</summary>
		[TestMethod]
		public void AnOrder_ThatIsPlaced_SaysByWhom() {
			_kit.Api.Documents["/supplyorders/8"]=ClinicalKit.ToJson(new B.SupplyOrder { SupplyOrderNum=8,SupplierNum=5,Note="",UserNum=9 });
			_kit.Api.Serve(ApiRowTables.Get<B.SupplyOrder>().Update!,call => _kit.Api.Documents["/supplyorders/8"].DeepClone(),call => "/supplyorders/8");
			B.SupplyOrder supplyOrderOld=new B.SupplyOrder { SupplyOrderNum=8,SupplierNum=5,Note="",UserNum=9,DatePlaced=new DateTime(2500,1,1) };
			foreach((long userNumOld,long userNum,string json) in new[] { (9L,9L,"9"),(9L,0L,"null"),(0L,0L,"null") }) {
				supplyOrderOld.UserNum=userNumOld;
				_kit.Api.Documents["/supplyorders/8"]=ClinicalKit.ToJson(new B.SupplyOrder { SupplyOrderNum=8,SupplierNum=5,Note="",UserNum=userNumOld });
				B.SupplyOrder supplyOrder=supplyOrderOld.Copy();
				supplyOrder.DatePlaced=new DateTime(2026,3,4);
				supplyOrder.UserNum=userNum;
				SupplySaves.UpdateOrder(supplyOrder,supplyOrderOld,isMarkingItems:false);
				ClinicalKit.AssertJson("{\"DatePlaced\":\"2026-03-04\",\"UserNum\":"+json+"}",_kit.GetBody());
			}
		}

		[TestMethod]
		public void Orders_AreMadeAndFilled_InOneCallEach() {
			_kit.Api.Serve(ApiRowTables.Get<B.SupplyOrder>().Create!,call => new JsonObject { ["SupplyOrderNum"]=8 });
			SupplySaves.CreateOrder(new object(),5);
			ClinicalKit.AssertJson("{\"SupplierNum\":5}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.CreateSupplyOrders,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["SupplyOrderNum"]=8 },new JsonObject { ["SupplyOrderNum"]=9 }) });
			Assert.AreEqual(2,SupplySaves.CreateOrders(new object(),new List<long> { 41,42 },isFromOrderQty:true));
			ClinicalKit.AssertJson("{\"SupplyNums\":[41,42],\"FromOrderQty\":true}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.AddSupplyOrderItems,call => new JsonObject { ["SupplyOrderNum"]=8 });
			SupplySaves.AddItems(8,new List<long> { 41 });
			CollectionAssert.AreEqual(new[] { "POST /supplyorders","POST /supplyorders/CreateMany","POST /supplyorders/8/AddItems" },_kit.TakeRequests());
			_kit.Store(new B.SupplyOrderItem { SupplyOrderItemNum=3,SupplyOrderNum=8,SupplyNum=41 });
			_kit.Api.Serve(ApiRowTables.Get<B.SupplyOrderItem>().Delete!,call => null,call => "/supplyorderitems/3");
			B.SupplyOrderItems.DeleteObject(new B.SupplyOrderItem { SupplyOrderItemNum=3 });
			_kit.Store(new B.SupplyOrder { SupplyOrderNum=8 });
			_kit.Api.Serve(ApiRowTables.Get<B.SupplyOrder>().Delete!,call => null,call => "/supplyorders/8");
			B.SupplyOrders.DeleteObject(new B.SupplyOrder { SupplyOrderNum=8 });
			CollectionAssert.AreEqual(new[] { "GET /supplyorderitems/3","DELETE /supplyorderitems/3","GET /supplyorders/8","DELETE /supplyorders/8" },_kit.TakeRequests());
		}

		[TestMethod]
		public void AReceipt_HasItsLots_AndTheAnswerTheWindowAskedFor() {
			_kit.Api.Serve(ApiOperations.ReceiveSupplies,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-03-04T08:00:00-08:00" });
			B.InventoryTracking.Receive(new List<B.SupplyReceiveLine> { new B.SupplyReceiveLine { SupplyOrderItemNum=3,Quantity=2,LotNumber=" A1 ",DateExpiry=new DateTime(2027,1,31) },
				new B.SupplyReceiveLine { SupplyOrderItemNum=4,Quantity=1 },new B.SupplyReceiveLine { SupplyOrderItemNum=5,Quantity=0 } });
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(2,body["Lines"]!.AsArray().Count);
			Assert.AreEqual("A1 2027-01-31",body["Lines"]![0]!["LotNumber"]+" "+body["Lines"]![0]!["DateExpiry"]);
			Assert.IsNull(body["Lines"]![1]!["LotNumber"]);
			Assert.AreEqual("Yes",(string)body["Answers"]!["more_than_ordered"]!);
		}
		#endregion Orders

		#region Stock
		///<summary>Automatic, no lot, a stored lot, and one typed from the package that is not stored yet are four things.</summary>
		[TestMethod]
		public void MaterialsConfirmed_SayWhichLot() {
			_kit.Api.Serve(ApiOperations.ConfirmSupplyMaterials,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-03-04T08:00:00-08:00",
				["ProcNumsSkipped"]=new JsonArray(12L) });
			List<long> listProcNumsSkipped=B.InventoryTracking.ConfirmMaterials(new List<long> { 11,12 },new List<B.SupplyUsageLine> { new B.SupplyUsageLine(11,41,-1,2),
				new B.SupplyUsageLine(11,42,0,1),new B.SupplyUsageLine(11,43,6,1),
				new B.SupplyUsageLine(11,44,-2,1) { LotNumber="Z9",DateExpiry=new DateTime(2028,5,1) } },"Package was thrown away");
			CollectionAssert.AreEqual(new List<long> { 12 },listProcNumsSkipped);
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEqual(new[] { "Auto   ","None   "," 6  ","  Z9 2028-05-01" },body["Lines"]!.AsArray()
				.Select(x => x!["Lot"]+" "+x["SupplyLotNum"]+" "+x["LotNumber"]+" "+x["DateExpiry"]).ToList());
			Assert.AreEqual("Package was thrown away Yes",body["ReasonImplantWithoutLot"]+" "+body["Answers"]!["lot_short"]);
			B.InventoryTracking.ConfirmMaterials(new List<long> { 11 },new List<B.SupplyUsageLine>());
			Assert.AreEqual(0,_kit.GetBody()["Lines"]!.AsArray().Count);
			Assert.IsFalse(_kit.GetBody().ContainsKey("ReasonImplantWithoutLot"));
		}

		///<summary>An answer that says 200 and lacks what the specification requires: staff are told that it was saved, else they receive the goods twice, and Save pressed again is the
		///same request. After the window read the order again, the same quantity is another delivery.</summary>
		[TestMethod]
		public void ReceivedButTheAnswerCannotBeRead_SaysItWasSaved_AndPressedAgainHasTheSameKey() {
			_kit.Api.Serve(ApiOperations.ReceiveSupplies,call => new JsonObject { ["Items"]=new JsonArray() });
			List<B.SupplyReceiveLine> listSupplyReceiveLines=new List<B.SupplyReceiveLine> { new B.SupplyReceiveLine { SupplyOrderItemNum=3,Quantity=2 } };
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Receive(listSupplyReceiveLines));
			Assert.IsTrue(ex.IsSavedUnread);
			StringAssert.StartsWith(ex.Message,"It was saved,");
			Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Receive(listSupplyReceiveLines));
			Assert.AreEqual(1,GetKeys().Distinct().Count(),"Pressed again.");
			Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Receive(new List<B.SupplyReceiveLine> { new B.SupplyReceiveLine { SupplyOrderItemNum=3,Quantity=2 } }));
			Assert.AreEqual(2,GetKeys().Distinct().Count(),"Another delivery.");
		}

		///<summary>An adjustment is saved without an object that says which one it is: the same one, pressed again right after an answer that did not arrive, is not made twice; after
		///another save it is a new one.</summary>
		[TestMethod]
		public void AnAdjustmentWithoutAUsableAnswer_PressedAgain_HasTheSameKey_UntilAnotherSave() {
			_kit.Api.Serve(ApiOperations.AdjustSupplyStock,call => null);
			Assert.IsTrue(Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Adjust(41,0,-1.5,"Dropped")).IsSavedUnread);
			Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Adjust(41,0,-1.5,"Dropped"));
			Assert.AreEqual(1,GetKeys().Distinct().Count(),"Pressed again.");
			Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Adjust(41,0,-2,"Dropped"));
			Assert.ThrowsExactly<ApiException>(() => B.InventoryTracking.Adjust(41,0,-1.5,"Dropped"));
			Assert.AreEqual(3,GetKeys().Distinct().Count(),"After another save.");
			_kit.Api.Serve(ApiOperations.AdjustSupplyStock,call => new JsonObject { ["SupplyNum"]=41 });
			B.InventoryTracking.Adjust(41,0,-3,"Dropped");
			B.InventoryTracking.Adjust(41,0,-3,"Dropped");
			Assert.AreEqual(5,GetKeys().Distinct().Count(),"The first of the two was answered: the second is another one.");
		}

		///<summary>A refusal did nothing: the same adjustment pressed again, after a right was given or something was corrected elsewhere, is a new try with a key of its own, also when
		///the try before the refused one got no answer.</summary>
		[TestMethod]
		public void AnAdjustmentThatWasRefused_PressedAgain_IsANewTry() {
			foreach((int status,string code) in new[] { (400,"validation_failed"),(403,"forbidden"),(409,"conflict"),(412,"precondition_failed"),(422,"not_possible"),(429,"too_many"),(401,"not_signed_in") }) {
				_kit.Api.Serve(ApiOperations.AdjustSupplyStock,call => throw new FakeSetupListsApi.Refusal(status,code,"Not now."));
				ApiException ex=Assert.Throws<ApiException>(() => B.InventoryTracking.Adjust(41,0,-status,"Dropped"));
				Assert.AreEqual(status,ex.Status);
				Assert.IsFalse(ex.IsSavedUnread);
				_kit.Api.Serve(ApiOperations.AdjustSupplyStock,call => new JsonObject { ["SupplyNum"]=41 });
				int count=GetKeys().Count;
				B.InventoryTracking.Adjust(41,0,-status,"Dropped");
				List<string> listKeys=GetKeys();
				Assert.IsFalse(listKeys.Take(count).Contains(listKeys.Last()),"Pressed again after a "+status+".");
			}
		}

		///<summary>save_in_doubt: a 409 that is no refusal. The message is the program's and says where to look, and nothing is sent again by itself.</summary>
		[TestMethod]
		public void ASaveInDoubt_SaysSo_AndIsNotTriedAgain() {
			_kit.Api.Serve(ApiOperations.AdjustSupplyStock,call => throw new FakeSetupListsApi.Refusal(409,"save_in_doubt","Not saved for sure."));
			ApiException ex=Assert.Throws<ApiException>(() => B.InventoryTracking.Adjust(41,0,-7,"Dropped"));
			Assert.IsTrue(ex.IsSaveInDoubt && ex.IsMaybeSaved);
			Assert.AreEqual("It may have been saved. Look before you save again.",ex.Message);
			Assert.AreEqual("",ex.UserDetail);
			Assert.AreEqual(ex.Message,ex.GetMessageAfter("It was not saved."));
			Assert.AreEqual(1,GetKeys().Count);
			Assert.IsFalse(OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsRefusedForGood(ex));
			Assert.IsTrue(ex.IsMaybeDone);
			Assert.AreEqual(ex.Message,OpenPmsDentalBusiness.Api.ProgramLinks.ProgramLinkRules.GetRefusalText(ex,"Sending"));
			ApiUnavailableException exNoAnswer=new ApiUnavailableException("adjustSupplyStock","No answer.");
			Assert.IsFalse(exNoAnswer.IsMaybeDone);
			typeof(ApiUnavailableException).GetProperty(nameof(ApiUnavailableException.MayHaveReachedApi))!.SetValue(exNoAnswer,true);//as the transport sets it
			Assert.IsTrue(exNoAnswer.IsMaybeDone);
			ApiException exRefused=new ApiException("adjustSupplyStock",409,"conflict","","Not now.");
			Assert.IsFalse(exRefused.IsMaybeDone);
			Assert.IsFalse(exRefused.IsMaybeSaved);
			Assert.AreEqual("It was not saved.\r\nNot now.",exRefused.GetMessageAfter("It was not saved."));
			foreach((ApiOperation apiOperation,string where) in new[] { (ApiOperations.SendEmailMessage,"sent e-mails"),(ApiOperations.SendTransworldPlacements,"collection entries"),(ApiOperations.SendCommText,"text messages"),
				(ApiOperations.SendClaims,"history"),(ApiOperations.SendStatements,"Billing"),(ApiOperations.RunLateCharges,"list of its runs"),(ApiOperations.RunWorkflowJob,"Workflow") })
			{
				string text=ApiException.GetInDoubtText(apiOperation.OperationId);
				StringAssert.Contains(text,where);
				Assert.IsFalse(text.Contains("not saved"),text);
			}
		}

		///<summary>An hour later the same adjustment is meant.</summary>
		[TestMethod]
		public void AKeptKey_OfASaveWithoutAnObject_IsForgottenAfterTenMinutes() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(_kit.Server.Address,_kit.ListLog);
			ApiSession apiSession=ApiSession.Open(apiTransport,manualTimeProvider,AreaKit.UserNumMe,ApiAuthMethod.Password,"WORKSTATION-1",null);
			_kit.Api.Serve(ApiOperations.RepairSupplyStock,call => null);
			ApiKeptSave apiKeptSave=new ApiKeptSave("repairSupplyStock","",new JsonObject());
			Assert.ThrowsExactly<ApiException>(() => ApiKeptSaves.Send<JsonObject>(apiSession,new object(),apiKeptSave,new ApiCall(ApiOperations.RepairSupplyStock)));
			Assert.AreSame(apiKeptSave,apiSession.KeptSaves.Get(new object(),"repairSupplyStock"));
			Assert.IsNull(apiSession.KeptSaves.Get(new object(),"repairSupplyStock 2"),"Another save.");
			Assert.IsNull(apiSession.KeptSaves.Get(new List<long>(),"repairSupplyStock"),"A list of a window's is itself.");
			manualTimeProvider.Advance(TimeSpan.FromMinutes(11));
			Assert.IsNull(apiSession.KeptSaves.Get(new object(),"repairSupplyStock"));
		}

		///<summary>What only reads does not say that it saved.</summary>
		[TestMethod]
		public void AReadWithoutAUsableAnswer_DoesNotSayItWasSaved() {
			ApiException ex=ApiException.MakeUnread(ApiOperations.GetSupplierSignIn.OperationId,200,"The answer could not be read.");
			Assert.IsFalse(ex.IsSavedUnread);
			Assert.AreEqual("The answer could not be read.",ex.Message);
		}

		private List<string> GetKeys() {
			return _kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Where(x => x!="").ToList();
		}

		[TestMethod]
		public void Adjustments_TheQuantityTyped_AndTheRepair() {
			_kit.Api.Serve(ApiOperations.AdjustSupplyStock,call => new JsonObject { ["SupplyNum"]=41 });
			B.InventoryTracking.Adjust(41,0,-1.5,"Dropped");
			Assert.AreEqual("-1.5 Dropped",((decimal)_kit.GetBody()["Quantity"]!).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" "+_kit.GetBody()["Reason"]);
			_kit.Api.Serve(ApiOperations.SetSupplyOnHand,call => new JsonObject { ["SupplyNum"]=41 });
			B.InventoryTracking.SetOnHand(41,3);
			_kit.Api.Serve(ApiOperations.RepairSupplyStock,call => new JsonObject { ["ProcNums"]=new JsonArray(11L,12L),["CountAwaiting"]=1,["CountSupplies"]=3,["CountLots"]=4 });
			B.SupplyRepairResult supplyRepairResult=B.InventoryTracking.Repair();
			Assert.AreEqual("2 1 3 4",supplyRepairResult.CountProcs+" "+supplyRepairResult.CountAwaiting+" "+supplyRepairResult.CountSupplies+" "+supplyRepairResult.CountLots);
			CollectionAssert.AreEqual(new[] { "POST /supplies/41/Adjust","POST /supplies/41/SetOnHand","POST /supplies/RepairStock" },_kit.TakeRequests());
		}

		[TestMethod]
		public void ACountedLine_IsSavedAtOnce_AndAScanIsAdded() {
			_kit.Api.Serve(ApiOperations.SaveSupplyCountLine,call => new JsonObject { ["SupplyCountLineNum"]=21,["SupplyCountNum"]=2,["SupplyNum"]=41,["SupplyLotNum"]=6,["LotNumber"]="",
				["QtyProgram"]=5,["QtyCounted"]=4,["UserNum"]=7 });
			B.SupplyCountLine supplyCountLine=B.InventoryTracking.SaveCountLine(new B.SupplyCountLine { SupplyNum=41,SupplyLotNum=6,LotNumber="A1",QtyCounted=1 },isAdded:true);
			Assert.AreEqual("21 2 6 A1 5 4",supplyCountLine.SupplyCountLineNum+" "+supplyCountLine.SupplyCountNum+" "+supplyCountLine.SupplyLotNum+" "+supplyCountLine.LotNumber+" "
				+supplyCountLine.QtyProgram+" "+supplyCountLine.QtyCounted);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue((bool)body["IsAdded"]! && body["SupplyCountNum"]==null && body["LotNumber"]==null);
			B.InventoryTracking.SaveCountLine(new B.SupplyCountLine { SupplyCountNum=2,SupplyNum=41,LotNumber="New",QtyCounted=0 },isAdded:false);
			body=_kit.GetBody();
			Assert.AreEqual("2 New",body["SupplyCountNum"]+" "+body["LotNumber"]);
			Assert.IsFalse(body.ContainsKey("IsAdded"));
			_kit.TakeRequests();
			_kit.Api.Documents["/supplycountlines/21"]=new JsonObject { ["SupplyCountLineNum"]=21 };
			_kit.Api.Serve(ApiOperations.DeleteSupplyCountLine,call => null,call => "/supplycountlines/21");
			B.InventoryTracking.DeleteCountLine(21);
			_kit.Api.Documents.Remove("/supplycountlines/21");
			B.InventoryTracking.DeleteCountLine(21);//gone already
			CollectionAssert.AreEqual(new[] { "GET /supplycountlines/21","DELETE /supplycountlines/21","GET /supplycountlines/21" },_kit.TakeRequests());
		}

		[TestMethod]
		public void ACount_IsPostedAndDiscarded_AndDirectWritersStop() {
			_kit.Api.Serve(ApiOperations.PostSupplyCount,call => new JsonObject { ["SupplyCountNum"]=2,["LinesAdjusted"]=3 });
			_kit.Api.Serve(ApiOperations.DiscardSupplyCount,call => new JsonObject { ["SupplyCountNum"]=2 });
			Assert.AreEqual(3,B.InventoryTracking.PostOpenCount(2,"Quarterly count"));
			ClinicalKit.AssertJson("{\"Reason\":\"Quarterly count\"}",_kit.GetBody());
			B.InventoryTracking.DiscardOpenCount(2);
			CollectionAssert.AreEqual(new[] { "POST /supplycounts/2/Post","POST /supplycounts/2/Discard" },_kit.TakeRequests());
			foreach(Action action in new Action[] { () => B.Supplies.Insert(new B.Supply()),() => B.Supplies.Update(new B.Supply()),() => B.Supplies.PlaceNew(new B.Supply(),0),
				() => B.SupplyOrders.Insert(new B.SupplyOrder()),() => B.SupplyOrders.Update(new B.SupplyOrder()),() => B.SupplyOrderItems.Insert(new B.SupplyOrderItem()),
				() => B.SupplyOrderItems.Update(new B.SupplyOrderItem()),() => B.Suppliers.Update(new B.Supplier()),() => B.SupplyLots.GetOrInsert(41,"A1",DateTime.MinValue,0),
				() => B.SupplyLots.UpdateNumberAndExpiry(new B.SupplyLot()),() => B.SupplySettings.Upsert(new B.SupplySetting()),
				() => B.InventoryTracking.PostCount(new List<B.SupplyCountLine>(),"x") })
			{
				Assert.ThrowsExactly<InvalidOperationException>(action);
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
		#endregion Stock
	}
}
