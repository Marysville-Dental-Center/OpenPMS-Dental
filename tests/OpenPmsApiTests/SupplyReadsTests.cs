// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): the windows of supplies and equipment over the stand-in API: what each asks and shows, a list in pages that changes meanwhile, a supply or an order that
// is gone, and no answer. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SupplyReadsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		///<summary>Instead of _api's, by "path?query": one page of several, or a refusal.</summary>
		private Func<string,JsonObject?> _funcAnswer=x => null;
		private int _status=200;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => {
				if(_status!=200) {
					return new FakeRawAnswer { Status=_status,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=_status,
						["code"]=_status==404 ? "not_found" : "unavailable" }.ToJsonString()) };
				}
				string request=x.PathAndQuery.Substring("/api/v1".Length);
				JsonObject? jsonObject=_funcAnswer(request);
				if(jsonObject!=null) {
					_api.DictAnswers[request.Split('?')[0]]=jsonObject;
				}
				return _api.Answer(x);
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Supplies || x==ApiArea.SetupLists;
			TasksKit.FillDefs(new B.Def { DefNum=1,Category=B.DefCat.SupplyCats,ItemName="Gloves" },new B.Def { DefNum=2,Category=B.DefCat.SupplyCats,ItemName="Burs",ItemOrder=1 });
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			B.Defs.ClearCache();
			_kit.Dispose();
		}

		#region The stand-in
		private static JsonObject ToJson<T>(T row) where T:B.TableBase => ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);

		private static JsonArray ToArray(IEnumerable<JsonObject> rows) => new JsonArray(rows.Select(x => (JsonNode?)x).ToArray());

		private static JsonObject MakeSupply(long supplyNum,string descript,double onHand=0,bool hasSettings=false) {
			JsonObject jsonObject=ToJson(new B.Supply { SupplyNum=supplyNum,SupplierNum=3,CatalogNumber="C-"+supplyNum,Descript=descript,Category=1,LevelOnHand=(float)onHand,BarCodeOrID="" });
			jsonObject["ETag"]="\"1\"";
			jsonObject["Settings"]=!hasSettings ? null : new JsonObject { ["SupplySettingNum"]=supplyNum+50,["SupplyNum"]=supplyNum,["ReorderLevel"]=4,["IsLotTracked"]=true,["IsImplant"]=true };
			return jsonObject;
		}

		private static JsonObject MakeLot(long supplyLotNum,long supplyNum,string lotNumber,double onHand) {
			JsonObject jsonObject=ToJson(new B.SupplyLot { SupplyLotNum=supplyLotNum,SupplyNum=supplyNum,LotNumber=lotNumber,DateExpiry=new DateTime(2027,5,1),QtyOnHand=onHand });
			jsonObject["ETag"]="\"1\"";
			return jsonObject;
		}

		private static JsonObject MakePage(params JsonObject[] rows) => new JsonObject { ["Items"]=ToArray(rows),["Count"]=rows.Length,["Next"]=null,["ServerDateTime"]="2026-09-01T09:00:00-07:00" };

		private static JsonObject MakeSuppliers() => ToJson(new B.Supplier { SupplierNum=3,Name="Synthetic Supply",Phone="(206)555-0101",CustomerId="A1",Website="",Note="" });

		private string TakeAsked() {
			string asked=string.Join(" | ",_api.ListAsked.Select(x => x.request));
			_api.ListAsked.Clear();
			return asked;
		}
		#endregion The stand-in

		#region The windows
		private static void Run<TForm>(Action<TForm> action,Action<TForm>? actionBefore=null) where TForm:Form,new() {
			ApiSendAsyncTests.RunInWindow(form => {
				using TForm formShown=new TForm();
				actionBefore?.Invoke(formShown);
				formShown.ShowInTaskbar=false;
				formShown.Opacity=0;
				formShown.Show(form);
				action(formShown);
				return Task.CompletedTask;
			});
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static void Click(Form form,string method) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,new object?[] { form,EventArgs.Empty });
		}

		private static string GetRows(Form form,string name="gridMain") => string.Join(" / ",Get<GridOD>(form,name).ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))));

		private static string ToRows(DataTable table) => string.Join(" / ",table.Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray.Select(y => y is DateTime dateTime ? dateTime.ToString("yyyy-MM-dd") : Convert.ToString(y,System.Globalization.CultureInfo.InvariantCulture)))));

		///<summary>With no answer the window says so once and closes itself.</summary>
		private void AssertClosesWithoutAnswer<TForm>(Action<TForm>? actionBefore=null) where TForm:Form,new() {
			_status=503;
			_kit.ListShown.Clear();
			Run(x => Assert.AreEqual(DialogResult.Cancel,x.DialogResult,typeof(TForm).Name),actionBefore);
			Assert.AreEqual(1,_kit.ListShown.Count,typeof(TForm).Name+": "+string.Join(" | ",_kit.ListShown));
			_status=200;
		}
		#endregion The windows

		#region Supplies
		[TestMethod]
		public void Supplies_AskOnce_WithTheirSettingsAndTheSuppliers() {
			JsonObject page=MakePage(MakeSupply(11,"Gloves, small",2,hasSettings:true),MakeSupply(12,"Gloves, large"));
			page["Suppliers"]=ToArray(new[] { MakeSuppliers() });
			_api.DictAnswers["/supplies/Shown"]=page;
			SuppliesToShow suppliesToShow=SupplyReads.GetSupplies(new List<long> { 3,4 },true,"glo ves",new List<long> { 1 },hasSuppliers:true);
			Assert.AreEqual("GET /supplies/Shown?SupplierNums=3,4&Categories=1&IncludeHidden=true&Search=glo%20ves&Parts=Suppliers&Limit=1000",TakeAsked());
			Assert.AreEqual("Gloves, small, Gloves, large",string.Join(", ",suppliesToShow.ListSupplies.Select(x => x.Descript)));
			Assert.AreEqual("Synthetic Supply",suppliesToShow.ListSuppliers!.Single().Name);
			Assert.IsTrue(suppliesToShow.GetSetting(11)!.IsImplant);
			Assert.AreEqual(4,suppliesToShow.GetSetting(11)!.ReorderLevel);
			Assert.IsFalse(suppliesToShow.GetSetting(12)!.IsLotTracked,"The defaults");
			Assert.AreEqual(0,SupplyReads.GetSupplies(new List<long>(),false,"",null).ListSupplies.Count,"No supplier chosen");
			Assert.AreEqual(0,SupplyReads.GetSupplies(null,false,new string('x',256),null).ListSupplies.Count,"No supply has a text as long as that");
			Assert.AreEqual("",TakeAsked());
		}

		[TestMethod]
		public void SuppliesWindow_OpensWithOneQuestion() {
			JsonObject page=MakePage(MakeSupply(11,"Gloves, small",2),MakeSupply(12,"Gloves, large"));
			page["Suppliers"]=ToArray(new[] { MakeSuppliers() });
			_api.DictAnswers["/supplies/Shown"]=page;
			Run<FormSupplies>(formSupplies => {
				StringAssert.Contains(GetRows(formSupplies),"Gloves, small");
				Assert.AreEqual(2,Get<GridOD>(formSupplies,"gridMain").ListGridRows.Count);
				StringAssert.Contains(GetRows(formSupplies),"Synthetic Supply");
				Assert.AreEqual("GET /supplies/Shown?Parts=Suppliers&Limit=1000",TakeAsked());
				_status=503;//a later question: what is shown stays
				Click(formSupplies,"checkShowHidden_Click");
				Assert.AreEqual(2,Get<GridOD>(formSupplies,"gridMain").ListGridRows.Count);
				Assert.AreEqual(1,_kit.ListShown.Count);
			});
			AssertClosesWithoutAnswer<FormSupplies>();
		}

		[TestMethod]
		public void AListInPages_ThatChangesMeanwhile_IsReadAgain_AndNoRowIsTwice() {
			int countAsked=0;
			JsonObject MakePart(int count,string? next,params long[] arrayNums) {
				JsonObject jsonObject=MakePage(arrayNums.Select(x => MakeSupply(x,"Supply "+x)).ToArray());
				jsonObject["Count"]=count;
				jsonObject["Next"]=next;
				return jsonObject;
			}
			_funcAnswer=x => {
				countAsked++;
				bool isSecond=x.Contains("Offset=");
				//the first time a supply is added between the pages
				return countAsked<=2 ? isSecond ? MakePart(4,null,2,3) : MakePart(3,"/supplies/Shown?Offset=2",1,2) : isSecond ? MakePart(4,null,3,4) : MakePart(4,"/supplies/Shown?Offset=2",1,2);
			};
			Assert.AreEqual("1,2,3,4",string.Join(",",SupplyReads.GetSupplies(null,false,"",null).ListSupplies.Select(x => x.SupplyNum)));
			Assert.AreEqual("GET /supplies/Shown?Limit=1000&Offset=2",TakeAsked().Split(" | ")[1]);
			Assert.AreEqual(4,countAsked);
			_funcAnswer=x => MakePart(countAsked++,null,1);
			Assert.AreEqual("changed_while_read",Assert.ThrowsExactly<ApiException>(() => SupplyReads.GetSupplies(null,false,"",null)).Code);
		}

		[TestMethod]
		public void Suppliers_AndAScan() {
			_api.DictAnswers["/suppliers"]=MakePage(MakeSuppliers());
			Assert.AreEqual("Synthetic Supply",B.Suppliers.GetAll().Single().Name);
			StringAssert.StartsWith(TakeAsked(),"GET /suppliers");
			JsonObject supply=MakeSupply(11,"Gloves");
			_api.DictAnswers["/supplies"]=MakePage(supply);
			Assert.AreEqual(11,B.Supplies.GetByScan(" 0123 ").Single().SupplyNum);
			StringAssert.Contains(TakeAsked(),"=0123");
			Assert.AreEqual(0,B.Supplies.GetByScan("  ").Count);
			Assert.AreEqual(0,B.Supplies.GetByScan(new string('1',300)).Count);
			Assert.AreEqual("",TakeAsked());
		}
		#endregion Supplies

		#region Orders
		private void ServeOrder() {
			JsonObject MakeLine(long num,JsonObject? supply,bool isShown,bool isLotTracked,double received) => new JsonObject {
				["Item"]=ToJson(new B.SupplyOrderItem { SupplyOrderItemNum=num,SupplyOrderNum=21,SupplyNum=num+10,Qty=(int)num,Price=1.5 }),["Supply"]=supply,["IsShownOnOrder"]=isShown,
				["IsLotTracked"]=isLotTracked,["QuantityReceived"]=received };
			_api.DictAnswers["/supplyorders/21/Whole"]=new JsonObject { ["Supplier"]=MakeSuppliers(),["Order"]=ToJson(new B.SupplyOrder { SupplyOrderNum=21,SupplierNum=3,Note="" }),
				["Items"]=ToArray(new[] { MakeLine(1,MakeSupply(11,"Gloves"),true,true,0.1+0.2),MakeLine(2,MakeSupply(12,"Burs"),false,false,0),MakeLine(3,null,false,false,1) }) };
		}

		[TestMethod]
		public void OrderItems_AreOneQuestion_AndReceiveShowsAlsoTheItemWithoutASupply() {
			ServeOrder();
			Assert.AreEqual("C-11|Gloves|1|1.5|1|11|0001-01-01",ToRows(B.SupplyOrderItems.GetItemsInfoForOrder(21)),"Without the item whose category is gone and that whose supply is");
			Assert.AreEqual("1,2,3",string.Join(",",B.SupplyOrderItems.GetSupplyItemsForOrder(21).Select(x => x.SupplyOrderItemNum)));
			Assert.AreEqual("GET /supplyorders/21/Whole | GET /supplyorders/21/Whole",TakeAsked());
			Assert.AreEqual(0,B.SupplyOrderItems.GetItemsInfoForOrder(0).Rows.Count);
			Assert.AreEqual("",TakeAsked());
			Run<FormSupplyReceive>(x => Assert.AreEqual("C-11|Gloves (lot)|1|0.3||| / C-12|Burs|2|0||| / |?|3|1|||",GetRows(x)),x => x.SupplyOrderNum=21);
			Assert.AreEqual("GET /supplyorders/21/Whole",TakeAsked());
			AssertClosesWithoutAnswer<FormSupplyReceive>(x => x.SupplyOrderNum=21);
			_status=404;
			Assert.AreEqual(0,SupplyReads.GetOrderLines(21).Count,"The order is gone.");
		}

		[TestMethod]
		public void Orders_AreInTheOrderOfTheirDates_AndOneThatIsNotPlacedIsPending() {
			_api.DictAnswers["/supplyorders"]=MakePage(ToJson(new B.SupplyOrder { SupplyOrderNum=5,SupplierNum=3,Note="" }),ToJson(new B.SupplyOrder { SupplyOrderNum=8,SupplierNum=3,DatePlaced=new DateTime(2026,3,2),Note="" }),
				ToJson(new B.SupplyOrder { SupplyOrderNum=6,SupplierNum=3,DatePlaced=new DateTime(2026,3,2),Note="" }),ToJson(new B.SupplyOrder { SupplyOrderNum=7,SupplierNum=3,DatePlaced=new DateTime(2026,1,9),Note="" }));
			Assert.AreEqual("7,6,8,5",string.Join(",",B.SupplyOrders.GetList(3,isReceivedIncluded:false).Select(x => x.SupplyOrderNum)));
			string asked=TakeAsked();
			StringAssert.Contains(asked,"SupplierNum=3");
			Assert.IsTrue(B.SupplyOrders.GetList(0).Last().IsPending());
			Assert.AreNotEqual(asked,TakeAsked());
		}

		[TestMethod]
		public void SupplyOrders_WithoutAnAnswer_ClosesAndSavesNothing() {
			AssertClosesWithoutAnswer<FormSupplyOrders>();
			Assert.AreEqual("",TakeAsked());
		}

		[TestMethod]
		public void NeededSupplies_OfOneDay_AreInTheOrderTheyWereWritten() {
			DateTime date=new DateTime(2026,3,2);
			_api.DictAnswers["/supplyneededs"]=MakePage(ToJson(new B.SupplyNeeded { SupplyNeededNum=9,DateAdded=date,Description="third" }),ToJson(new B.SupplyNeeded { SupplyNeededNum=4,DateAdded=date,Description="second" }),
				ToJson(new B.SupplyNeeded { SupplyNeededNum=12,DateAdded=date.AddDays(-1),Description="first" }));
			Assert.AreEqual("first,second,third",string.Join(",",B.SupplyNeededs.CreateObjects().Select(x => x.Description)));
		}
		#endregion Orders

		#region Stock and the count
		private void ServeStock() {
			JsonObject MakeMovement(long num,string type,double quantity,long? patNum,JsonObject? patient,long? itemNum,JsonObject? order) => new JsonObject { ["SupplyLedgerNum"]=num,["SupplyNum"]=11,["SupplyLotNum"]=31,
				["LedgerType"]=type,["Quantity"]=quantity,["UnitCost"]=2,["ProcNum"]=null,["PatNum"]=patNum,["SupplyOrderItemNum"]=itemNum,["DispSupplyNum"]=null,["UserNum"]=7,
				["DateTimeEntry"]="2026-02-0"+num+"T10:00:00-08:00",["Reason"]="",["SupplyCountLineNum"]=null,["UserName"]="Example",["Patient"]=patient,["Order"]=order };
			JsonObject stock=MakePage(MakeMovement(1,"Receive",5,null,null,41,new JsonObject { ["SupplyOrderNum"]=21,["DatePlaced"]="2026-01-15" }),MakeMovement(2,"Receive",1,null,null,42,null),
				MakeMovement(3,"Use",-1,5,new JsonObject { ["PatNum"]=5,["LName"]="Sampleton",["FName"]="Ada",["Preferred"]="",["MiddleI"]="Q" },null,null),MakeMovement(4,"Use",-1,6,null,null,null),
				MakeMovement(5,"Receive",1,null,null,43,new JsonObject { ["SupplyOrderNum"]=22,["DatePlaced"]=null }));
			stock["Supply"]=MakeSupply(11,"Implant",5,hasSettings:true);
			stock["QtyWithoutLot"]=1.5;
			stock["Lots"]=ToArray(new[] { MakeLot(31,11,"A123",3.5),MakeLot(32,11,"B456",0) });
			stock["Offset"]=0;
			_api.DictAnswers["/supplies/11/Stock"]=stock;
		}

		[TestMethod]
		public void Stock_IsOneQuestion_AndEmptyLotsAskNothing() {
			ServeStock();
			Run<FormSupplyStock>(formSupplyStock => {
				Assert.AreEqual("GET /supplies/11/Stock?Limit=1000",TakeAsked());
				Assert.AreEqual(1,Get<GridOD>(formSupplyStock,"gridLots").ListGridRows.Count);
				string movements=GetRows(formSupplyStock,"gridLedger");
				StringAssert.Contains(movements,"Order of "+new DateTime(2026,1,15).ToShortDateString());
				StringAssert.Contains(movements,"A deleted order");
				StringAssert.Contains(movements,"Pending order");
				StringAssert.Contains(movements,"Sampleton, Ada Q");
				StringAssert.Contains(movements,"A123");
				Get<OpenPmsDental.UI.CheckBox>(formSupplyStock,"checkShowEmptyLots").Checked=true;
				Click(formSupplyStock,"checkShowEmptyLots_Click");
				Assert.AreEqual(2,Get<GridOD>(formSupplyStock,"gridLots").ListGridRows.Count);
				Assert.AreEqual("",TakeAsked());
			},x => x.SupplyNum=11);
			AssertClosesWithoutAnswer<FormSupplyStock>(x => x.SupplyNum=11);
			_status=404;
			Run<FormSupplyStock>(x => Assert.AreEqual(DialogResult.Cancel,x.DialogResult),x => x.SupplyNum=11);
			StringAssert.Contains(_kit.ListShown.Last(),"deleted by another user");
			Assert.AreEqual(0,B.SupplyLedgers.GetSumWithoutLot(11));
			_status=200;
			Assert.AreEqual(1.5,B.SupplyLedgers.GetSumWithoutLot(11));
			Assert.AreEqual("GET /supplies/11/Stock?Limit=0",TakeAsked());
		}

		[TestMethod]
		public void OpenCount_IsSaidWithItsLines_AndRowsAreAskedWithTheSupplies() {
			JsonObject count=new JsonObject { ["SupplyCountNum"]=51,["CountStatus"]="Posting",["UserNum"]=7,["DateTimeEntry"]="2026-02-01T10:00:00-08:00",["UserNumClosed"]=null,["DateTimeClosed"]=null,["Reason"]="" };
			_api.DictAnswers["/supplycounts/Open"]=new JsonObject { ["Count"]=count,["UserName"]="Example",["CountLines"]=4,["IsPostStopped"]=true,["Lines"]=null,["Supplies"]=null };
			string description=B.InventoryTracking.GetOpenCountDescription();
			StringAssert.Contains(description,"4");
			_api.DictAnswers["/supplycounts/Open"]["IsPostStopped"]=false;
			Assert.AreNotEqual(description,B.InventoryTracking.GetOpenCountDescription());
			Assert.AreEqual("GET /supplycounts/Open | GET /supplycounts/Open",TakeAsked());
			_api.DictAnswers["/supplycounts/Open"]["Count"]=null;
			Assert.IsNull(B.InventoryTracking.GetOpenCountDescription());
			TakeAsked();
			_api.DictAnswers["/supplycounts/Open"]=new JsonObject { ["Count"]=count.DeepClone(),["UserName"]="Example",["CountLines"]=1,["IsPostStopped"]=false,
				["Lines"]=ToArray(new[] { new JsonObject { ["SupplyCountLineNum"]=61,["SupplyCountNum"]=51,["SupplyNum"]=11,["SupplyLotNum"]=31,["LotNumber"]="A123",["DateExpiry"]="2027-05-01",["QtyProgram"]=3,["QtyCounted"]=2,
					["QtyPosted"]=0,["UserNum"]=7,["DateTimeEntry"]="2026-02-01T10:00:00-08:00" } }),
				["Supplies"]=ToArray(new[] { new JsonObject { ["Supply"]=MakeSupply(11,"Implant"),["Rows"]=ToArray(new[] { new JsonObject { ["SupplyLotNum"]=31,["LotNumber"]="A123",["DateExpiry"]="2027-05-01",["QtyProgram"]=3 },
					new JsonObject { ["SupplyLotNum"]=null,["LotNumber"]="",["DateExpiry"]=null,["QtyProgram"]=0 } }) } }) };
			SupplyCountToShow supplyCountToShow=SupplyReads.GetCountOpen(hasLines:true,new long[] { 11,12 });
			Assert.AreEqual("GET /supplycounts/Open?Parts=Lines&SupplyNums=11,12",TakeAsked());
			Assert.AreEqual(2,supplyCountToShow.ListLines.Single().QtyCounted);
			Assert.AreEqual("Implant",supplyCountToShow.GetSupply(11)!.Descript);
			Assert.IsNull(supplyCountToShow.GetSupply(12),"Gone");
			Assert.AreEqual("31 3, 0 0",string.Join(", ",supplyCountToShow.GetRows(11).Select(x => x.SupplyLotNum+" "+x.QtyProgram)));
		}
		#endregion Stock and the count

		#region Procedures, the report, the dispensary
		private void ServeMaterials(bool isAwaiting) {
			_api.DictAnswers["/supplyprocpendings/Materials"]=new JsonObject { ["Procs"]=ToArray(new[] { new JsonObject { ["ProcNum"]=71,["PatNum"]=5,["ProcDate"]="2026-02-01",["ProcStatus"]="C",["ToothNum"]="8",["CodeNum"]=1,
					["ProcCode"]="T1234",["AbbrDesc"]="Exam",["IsAwaiting"]=isAwaiting,["Held"]=ToArray(new[] { new JsonObject { ["SupplyNum"]=11,["SupplyLotNum"]=31,["Quantity"]=1 },
						new JsonObject { ["SupplyNum"]=12,["SupplyLotNum"]=33,["Quantity"]=1 } }),
					["Defaults"]=ToArray(new[] { new JsonObject { ["SupplyNum"]=12,["SupplyLotNum"]=null,["Lot"]="Auto",["Quantity"]=2 },new JsonObject { ["SupplyNum"]=12,["SupplyLotNum"]=null,["Lot"]=null,["Quantity"]=2 } }) } }),
				["Supplies"]=ToArray(new[] { MakeSupply(11,"Implant",hasSettings:true),MakeSupply(12,"Gloves") }),["Lots"]=ToArray(new[] { MakeLot(31,11,"A123",3),MakeLot(33,12,"G1",3) }),
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5) } };
		}

		[TestMethod]
		public void Materials_OfProcedures_AreOneQuestion() {
			ServeMaterials(isAwaiting:true);
			SupplyMaterialsToShow supplyMaterialsToShow=SupplyReads.GetMaterials(new List<long> { 71 });
			Assert.AreEqual("GET /supplyprocpendings/Materials?ProcNums=71",TakeAsked());
			Assert.AreEqual("-1,0",string.Join(",",supplyMaterialsToShow.ListDefaults.Select(x => x.SupplyLotNum)),"A lot the program chooses, and none");
			Assert.AreEqual(71,supplyMaterialsToShow.ListProcNumsAwaiting.Single());
			Assert.AreEqual(B.ProcStat.C,supplyMaterialsToShow.ListProcedures.Single().ProcStatus);
			string text=MaterialsUsedL.GetImplantLotText(supplyMaterialsToShow);
			StringAssert.Contains(text,"A123");
			Assert.IsFalse(text.Contains("G1"),"Only an implant's lot");
			Assert.AreEqual(0,SupplyReads.GetMaterials(new List<long>()).ListHeld.Count);
			Assert.AreEqual("",TakeAsked());
			ServeMaterials(isAwaiting:false);
			Assert.AreEqual(0,SupplyReads.GetMaterials(new List<long> { 71 }).ListProcNumsAwaiting.Count);
		}

		[TestMethod]
		public void AwaitingMaterials_AndDispensed_HaveTheColumnsOfTheProgramsQueries() {
			_api.DictAnswers["/supplyprocpendings/Shown"]=MakePage(new JsonObject { ["SupplyProcPendingNum"]=1,["ProcNum"]=71,["PatNum"]=5,["UserNum"]=7,["DateTimeEntry"]="2026-02-01T10:00:00-08:00",["CodeNum"]=1,
				["ProcDate"]="2026-02-01",["ToothNum"]="8",["Surf"]="",["ProcCode"]="T1234",["Descript"]="Exam",["LName"]="",["FName"]="" });
			DataRow dataRow=B.SupplyProcPendings.GetTableAll().Rows[0];
			Assert.AreEqual("71 T1234 Exam",dataRow["ProcNum"]+" "+dataRow["ProcCode"]+" "+dataRow["Descript"]);
			Assert.AreEqual("GET /supplyprocpendings/Shown?Limit=1000",TakeAsked());
			_api.DictAnswers["/dispsupplies/Shown"]=MakePage(new JsonObject { ["DispSupplyNum"]=1,["SupplyNum"]=11,["ProvNum"]=2,["DateDispensed"]="2026-02-01",["DispQuantity"]=1.5,["Note"]="n",["Descript"]="Gloves" });
			Assert.AreEqual("Gloves|2026-02-01|1.5|n",ToRows(B.DispSupplies.RefreshDispensary(2)));
			Assert.AreEqual("GET /dispsupplies/Shown?ProvNum=2&Limit=1000",TakeAsked());
			Assert.AreEqual(0,B.DispSupplies.RefreshDispensary(0).Rows.Count);
			Assert.AreEqual("",TakeAsked());
		}

		[TestMethod]
		public void OtherWindows_WithoutAnAnswer_SaySo_AndClose() {
			AssertClosesWithoutAnswer<FormSupplyProcPendings>();
			AssertClosesWithoutAnswer<FormMaterialsUsed>(x => x.ListProcNums=new List<long> { 71 });
			AssertClosesWithoutAnswer<FormSupplyAdjust>(x => x.SupplyNum=11);
			AssertClosesWithoutAnswer<FormEquipment>();
		}

		///<summary>Each change saves all materials of the code. After a save that could not be read again, the list was the one before it, and the next change took the saved one back.</summary>
		[TestMethod]
		public void DefaultMaterials_SavedButNotReadAgain_TheNextChangeStartsFromWhatWasSaved() {
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001",Descript="Sample" } },"ProcedureCode"));
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Supplies;
			_api.DictAnswers["/supplyproccodes"]=MakePage(ToJson(new B.SupplyProcCode { SupplyProcCodeNum=1,CodeNum=31,SupplyNum=11,Quantity=1 }),
				ToJson(new B.SupplyProcCode { SupplyProcCodeNum=2,CodeNum=31,SupplyNum=12,Quantity=2,ItemOrder=1 }));
			_api.DictAnswers["/supplies"]=MakePage(ToJson(new B.Supply { SupplyNum=11,CatalogNumber="C-11",Descript="Gloves",BarCodeOrID="" }),
				ToJson(new B.Supply { SupplyNum=12,CatalogNumber="C-12",Descript="Burs",BarCodeOrID="" }));
			_api.DictAnswers["/supplyproccodes/ReplaceForCode"]=new JsonObject { ["Items"]=new JsonArray() };
			try {
				Run<FormSupplyProcCodes>(formSupplyProcCodes => {
					void SetQuantity(int row,string quantity) {
						Get<GridOD>(formSupplyProcCodes,"gridMaterials").ListGridRows[row].Cells[2].Text=quantity;
						typeof(FormSupplyProcCodes).GetMethod("gridMaterials_CellLeave",FLAGS)!.Invoke(formSupplyProcCodes,
							new object[] { formSupplyProcCodes,new ODGridClickEventArgs(2,row,MouseButtons.Left) });
					}
					Assert.AreEqual("C-11|Gloves|1 / C-12|Burs|2",GetRows(formSupplyProcCodes,"gridMaterials"));
					_funcAnswer=x => {
						if(x.StartsWith("/supplyproccodes/ReplaceForCode",StringComparison.Ordinal)) {
							_status=503;//this save is answered, and nothing after it
						}
						return null;
					};
					SetQuantity(0,"3");
					Assert.AreEqual(1,_kit.ListShown.Count,string.Join(" | ",_kit.ListShown));
					Assert.AreEqual("C-11|Gloves|3 / C-12|Burs|2",GetRows(formSupplyProcCodes,"gridMaterials"));
					_status=200;
					_api.DictAnswers["/supplyproccodes"]=MakePage(ToJson(new B.SupplyProcCode { SupplyProcCodeNum=1,CodeNum=31,SupplyNum=11,Quantity=3 }),
						ToJson(new B.SupplyProcCode { SupplyProcCodeNum=2,CodeNum=31,SupplyNum=12,Quantity=2,ItemOrder=1 }));//the save compares with it
					_api.ListAsked.Clear();
					SetQuantity(1,"4");
					JsonObject body=JsonNode.Parse(_api.ListAsked.Single(x => x.request.StartsWith("POST",StringComparison.Ordinal)).body)!.AsObject();
					Assert.AreEqual("11: 3, 12: 4",string.Join(", ",body["Items"]!.AsArray().Select(x => x!["SupplyNum"]+": "+(double)x["Quantity"]!)));
					//Refused, and not read either: what was typed is not shown as if it were saved.
					SetQuantity(0,"9");
					Assert.AreEqual("C-11|Gloves|3 / C-12|Burs|4",GetRows(formSupplyProcCodes,"gridMaterials"));
				});
			}
			finally {
				B.ProcedureCodes.ClearCache();
			}
		}
		#endregion Procedures, the report, the dispensary

		#region Equipment
		[TestMethod]
		public void Equipment_IsFilteredAsTheProgramsQueryDoes() {
			DateTime date=new DateTime(2026,2,1);
			_api.DictAnswers["/equipments"]=MakePage(ToJson(new B.Equipment { EquipmentNum=9,Description="Chair",SerialNumber="ab12",Location="Room 1",DatePurchased=date,ModelYear="",Status="" }),
				ToJson(new B.Equipment { EquipmentNum=2,Description="Rétractor",SerialNumber="CD34",Location="",DatePurchased=date,DateSold=date.AddDays(5),ModelYear="",Status="" }),
				ToJson(new B.Equipment { EquipmentNum=3,Description="Lamp",SerialNumber="",Location="",DatePurchased=date.AddYears(-1),ModelYear="",Status="" }));
			string GetNums(DateTime from,DateTime to,B.EnumEquipmentDisplayMode display,string text="") => string.Join(",",B.Equipments.GetList(from,to,display,text).Select(x => x.EquipmentNum));
			Assert.AreEqual("3,2,9",GetNums(DateTime.MinValue.AddDays(1),DateTime.MaxValue,B.EnumEquipmentDisplayMode.All));
			Assert.AreEqual("2,9",GetNums(date,date,B.EnumEquipmentDisplayMode.Purchased));
			Assert.AreEqual("",GetNums(date,date,B.EnumEquipmentDisplayMode.Sold));
			Assert.AreEqual("2",GetNums(date.AddDays(5),date.AddDays(5),B.EnumEquipmentDisplayMode.All));
			Assert.AreEqual("2",GetNums(DateTime.MinValue.AddDays(1),DateTime.MaxValue,B.EnumEquipmentDisplayMode.All,"retr"));
			Assert.AreEqual("9",GetNums(DateTime.MinValue.AddDays(1),DateTime.MaxValue,B.EnumEquipmentDisplayMode.All,"room"));
			Assert.IsTrue(B.Equipments.HasExisting(new B.Equipment { EquipmentNum=2,SerialNumber="AB12" }));
			Assert.IsFalse(B.Equipments.HasExisting(new B.Equipment { EquipmentNum=9,SerialNumber="AB12" }));
			Assert.AreEqual(4,B.Equipments.GenerateSerialNum().Length);
		}
		#endregion Equipment
	}
}
