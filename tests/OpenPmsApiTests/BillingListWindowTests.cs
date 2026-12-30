// READS-RECALLS, section 4 (docs/port-notes/READS-RECALLS.md): the Billing List, read once from a scratch database and once from the stand-in of the API: the same cells; what it asks; all statements chosen when the
// list comes, and afterwards those that staff chose; and the two small questions beside it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.StatementsArea;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using Statement=OpenPmsDentalBusiness.Statement;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class BillingListWindowTests {
		private const string BILLING="/api/v1/statements/BillingList";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateLast=DateTime.Today.AddDays(-35);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static readonly Dictionary<string,Patient> _dictPatients=new Dictionary<string,Patient>();
		private static readonly Dictionary<string,Statement> _dictStatements=new Dictionary<string,Statement>();

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Statements,isApi) {
			}
		}

		#region The practice
		private static void AddPatient(string lName,int billingType,double balTotal,double insEst,double payPlanDue) {
			Patient patient=new Patient { LName=lName,FName="Pat",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,3,4),BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[billingType].DefNum,
				BalTotal=balTotal,InsEst=insEst,PayPlanDue=payPlanDue };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			_dictPatients[lName]=Patients.GetPat(patient.PatNum);
		}

		private static void AddStatement(string name,string lName,StatementMode statementMode,bool isSent,DateTime dateSent) {
			Statement statement=new Statement { PatNum=_dictPatients[lName].PatNum,Mode_=statementMode,IsSent=isSent,DateSent=dateSent,DateRangeFrom=DateTime.Today.AddDays(-45),DateRangeTo=new DateTime(2200,1,1),
				Note="",NoteBold="",EmailSubject="",EmailBody="" };
			statement.StatementNum=Crud.StatementCrud.Insert(statement);
			_dictStatements[name]=statement;
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsBilling").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			AddPatient("Alder",1,120.5,20.25,15);
			AddPatient("Birch",0,-3,0,0);
			AddPatient("Cedar",0,1234,0,0);
			AddStatement("Old","Alder",StatementMode.Mail,isSent:true,_dateLast);
			AddStatement("Alder","Alder",StatementMode.Email,isSent:false,DateTime.Today);
			AddStatement("Birch","Birch",StatementMode.Mail,isSent:false,DateTime.Today);
			AddStatement("Cedar","Cedar",StatementMode.Electronic,isSent:false,DateTime.Today);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		///<summary>In the order given, or those of StatementNums.</summary>
		private static JsonObject MakeBilling(Dictionary<string,string> dictQuery,params string[] arrayNames) {
			List<Statement> listStatements=dictQuery.TryGetValue("StatementNums",out string? statementNums)
				? statementNums.Split(',').Select(x => _dictStatements.Values.First(y => y.StatementNum==long.Parse(x))).ToList() : arrayNames.Select(x => _dictStatements[x]).ToList();
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,listStatements.Select(x => {
				Patient patient=_dictPatients.Values.First(y => y.PatNum==x.PatNum);
				return ScreenPractice.ToNode(new BillingListRow { StatementNum=x.StatementNum,PatNum=x.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,
					BillingType=patient.BillingType,IsSent=x.IsSent,DateSent=DateOnly.FromDateTime(x.DateSent),Mode=x.Mode_.ToString(),StatementType="NotSet",LimitedCustomFamily="None",
					DateLastStatement=patient.LName=="Alder" ? DateOnly.FromDateTime(_dateLast) : (DateOnly?)null,BalTotal=(decimal)patient.BalTotal,InsEst=(decimal)patient.InsEst,PayPlanDue=(decimal)patient.PayPlanDue,
					ETag="\"s"+x.StatementNum+"\"",Options=!dictQuery.ContainsKey("Parts") ? null : new BillingListRowOptions { DateRangeFrom=DateOnly.FromDateTime(x.DateRangeFrom) } });
			}).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(listStatements.Select(x => x.PatNum).ToList()) };
			return jsonObject;
		}

		[TestMethod]
		public void TheBillingList_IsTheSame_InBothOrders() {
			string[][] arrayOrders=new[] { new[] { "Birch","Cedar","Alder" },new[] { "Alder","Birch","Cedar" } };//by billing type, by name
			for(int i=0;i<arrayOrders.Length;i++) {
				int order=i;
				(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormBilling(),"FormBilling_Load","gridBill","FillGrid",
					x => WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboOrder").SelectedIndex=order,BILLING,x => MakeBilling(x,arrayOrders[order]));
				CollectionAssert.AreEqual(arrayOrders[i].Select(x => x+", Pat").ToList(),listRows.Select(x => x.Split('|')[0]).ToList());
				StringAssert.Contains(listRows.Single(x => x.StartsWith("Alder")),"|Email|"+_dateLast.ToShortDateString()+"|120.50|20.25|100.25|15.00");
				Assert.IsTrue(asked=="" || asked=="/statements/BillingList?Order="+(i==0 ? "BillingType" : "Name"),asked);//the first is what the window asked when it was opened
			}
		}

		[TestMethod]
		public void WhileTheListLoads_ItIsNotPrinted() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[BILLING]=x => MakeBilling(x,"Birch","Cedar","Alder");
			rig.AssertWaitsForItsList(() => new FormBilling(),"FormBilling_Load",x => { },"_apiList","FillGrid","butPrintList_Click");
		}

		///<summary>All are chosen for Send when the list comes, once; then the choice is that of staff, also after Refresh.</summary>
		[TestMethod]
		public void AllAreChosenAtFirst_ThenWhatStaffChose() {
			using Rig rig=new Rig(isApi:true);
			string[] arrayNames={ "Birch","Cedar","Alder" };
			rig.Practice.DictLists[BILLING]=x => MakeBilling(x,arrayNames);
			InWindow(() => new FormBilling(),"FormBilling_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridBill");
				string Selected() => WindowRig.Get<Control>(form,"labelSelected").Text;
				WaitUntil(() => grid.ListGridRows.Count==3,"the list");
				Pump();
				Assert.AreEqual(3,grid.SelectedIndices.Length);
				Assert.AreEqual("Selected=3",Selected());
				Assert.AreEqual("Total=3",WindowRig.Get<Control>(form,"labelTotal").Text);
				grid.SetAll(false);
				grid.SetSelected(2,true);
				rig.TakeAsked();
				arrayNames=new[] { "Cedar","Alder" };
				rig.Happens("statement.updated",_dictPatients["Birch"].PatNum);
				form.ProcessSignalODs(new List<Signalod> { new Signalod { IType=InvalidType.BillingList } });
				Pump(300);
				Assert.AreEqual("",rig.TakeAsked(),"The list does not move under the hands of who chooses.");
				Assert.AreEqual(3,grid.ListGridRows.Count);
				WindowRig.Call(form,"butRefresh_Click");
				WaitUntil(() => grid.ListGridRows.Count==2,"the new list");
				Pump();
				CollectionAssert.AreEqual(new[] { 1 },grid.SelectedIndices);
				Assert.AreEqual("Selected=1",Selected());
			});
		}

		///<summary>One that waits in a print batch is unsent until staff say that it printed: Yes deleted it with the others, and the question did not say so.</summary>
		[TestMethod]
		public void Closing_SaysHowManyOfTheUnsentWaitToBePrinted() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[BILLING]=x => MakeBilling(x,"Birch","Cedar","Alder");
			rig.Practice.DictLists["/api/v1/workflow/statementmailings"]=x => ScreenPractice.ToNode(new WorkflowStatementMailingList { Items=new List<WorkflowStatementMailing> {
				new WorkflowStatementMailing { MailingNum=1,RunNum=1,State="Waiting",StatementNums=new List<long> { _dictStatements["Birch"].StatementNum,_dictStatements["Cedar"].StatementNum,987654 } },
				new WorkflowStatementMailing { MailingNum=2,RunNum=1,State="Printed",StatementNums=new List<long> { _dictStatements["Alder"].StatementNum } } } });
			List<string> listMessages=InWindow(() => new FormBilling(),"FormBilling_Load",form => {
				WaitUntil(() => WindowRig.Get<GridOD>(form,"gridBill").ListGridRows.Count==3,"the list");
				WindowRig.CallWith(form,"FormBilling_FormClosing",new FormClosingEventArgs(CloseReason.UserClosing,false));
			});
			StringAssert.Contains(listMessages.Single(),"delete all unsent bills?");
			StringAssert.Contains(listMessages.Single(),"Waiting in Print Batches to be printed: 2.");
		}

		///<summary>The program logs off by itself while the list is open: its question stood on the screen, and the user stayed signed in. As No: nothing is deleted.</summary>
		[TestMethod]
		public void Closing_AtAForcedLogOff_AsksNothing_AndDeletesNothing() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[BILLING]=x => MakeBilling(x,"Birch","Cedar","Alder");
			FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
			try {
				List<string> listMessages=InWindow(() => new FormBilling(),"FormBilling_Load",form => {
					WaitUntil(() => WindowRig.Get<GridOD>(form,"gridBill").ListGridRows.Count==3,"the list");
					rig.TakeAsked();
					PatientNoteL.IsLogOffForced=true;
					WindowRig.CallWith(form,"FormBilling_FormClosing",formClosingEventArgs);
					Assert.AreEqual("",rig.TakeAsked());
				});
				Assert.AreEqual(0,listMessages.Count);
				Assert.IsFalse(formClosingEventArgs.Cancel);
			}
			finally {
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>A statement can outlive its patient's row: Go To says so, whichever way the list was read. It stopped with an error.</summary>
		[TestMethod]
		public void GoTo_SomebodyWhoIsGone_IsSaid_AndNobodyIsChosen() {
			List<long> listPatNumsChosen=new List<long>();
			int countModules=0;
			void Chosen(object? sender,PatientSelectedEventArgs e) => listPatNumsChosen.Add(e.Patient_.PatNum);
			GlobalFormOpenDental.GoToModuleDelegate goToModuleBefore=GlobalFormOpenDental.GoToModule;
			GlobalFormOpenDental.EventPatientSelected+=Chosen;
			GlobalFormOpenDental.GoToModule=(moduleType,dateSelected,listPinApptNums,selectedAptNum,claimNum,patNum,docNum,doShowSearch) => countModules++;
			try {
				foreach(bool isApi in new[] { false,true }) {
					listPatNumsChosen.Clear();
					countModules=0;
					using Rig rig=new Rig(isApi);
					if(isApi) {
						rig.Practice.DictLists[BILLING]=x => MakeBilling(x,"Birch","Cedar","Alder");
					}
					List<string> listMessages=InWindow(() => new FormBilling(),"FormBilling_Load",form => {
						GridOD grid=WindowRig.Get<GridOD>(form,"gridBill");
						WaitUntil(() => grid.ListGridRows.Count==3,"the list");
						Pump();
						void GoTo(string lName) {
							grid.SetAll(false);
							grid.SetSelected(GetRows(grid).FindIndex(x => x.StartsWith(lName)),true);
							WindowRig.Call(form,"menuItemGoTo_Click");
						}
						GoTo("Alder");
						Crud.PatientCrud.Delete(_dictPatients["Cedar"].PatNum);
						try {
							GoTo("Cedar");
						}
						finally {
							Crud.PatientCrud.Insert(_dictPatients["Cedar"],useExistingPK:true);
						}
					});
					StringAssert.Contains(listMessages.Single(),"The patient no longer exists.");
					CollectionAssert.AreEqual(new[] { _dictPatients["Alder"].PatNum },listPatNumsChosen);
					Assert.AreEqual(1,countModules);
				}
			}
			finally {
				GlobalFormOpenDental.EventPatientSelected-=Chosen;
				GlobalFormOpenDental.GoToModule=goToModuleBefore;
			}
		}

		[TestMethod]
		public void WhetherAnythingIsUnsent_AndWhatIsSent_AreOneQuestionEach() {
			using Rig rig=new Rig(isApi:true);
			int count=2;
			rig.Practice.DictLists[BILLING]=x => {
				JsonObject jsonObject=MakeBilling(x,"Birch","Cedar");
				if(x.GetValueOrDefault("Limit")=="0") {
					jsonObject["Items"]=new JsonArray();
					jsonObject["Count"]=count;
				}
				return jsonObject;
			};
			Assert.IsTrue(BillingReads.HasUnsent(0));
			Assert.AreEqual("/statements/BillingList?Limit=0",rig.TakeAsked());
			count=0;
			Assert.IsFalse(BillingReads.HasUnsent(4));
			Assert.AreEqual("/statements/BillingList?Limit=0&ClinicNums=4",rig.TakeAsked());
			List<long> listStatementNums=new[] { "Cedar","Alder" }.Select(x => _dictStatements[x].StatementNum).ToList();
			Assert.AreEqual(string.Join(",",listStatementNums),string.Join(",",Statements.GetStatements(listStatementNums).Select(x => x.StatementNum)),"by their numbers, in the order that was asked for");
			rig.TakeAsked();
			List<Statement> listStatements=BillingReads.GetChosen(listStatementNums);
			Assert.AreEqual("Electronic,Email",string.Join(",",listStatements.Select(x => x.Mode_)));
			Assert.AreEqual(DateTime.Today.AddDays(-45),listStatements[0].DateRangeFrom);
			Assert.AreEqual("/statements/BillingList?StatementNums="+string.Join(",",listStatementNums)+"&Parts=Options&Limit=2",rig.TakeAsked());
		}

		///<summary>The Statement window for one reads who heads the family with the statement; for many, one save has what was chosen, and nothing of what differs between them.</summary>
		[TestMethod]
		public void TheStatementWindow_ForOneAndForMany() {
			using Rig rig=new Rig(isApi:true);
			Statement statement=_dictStatements["Alder"];
			rig.Practice.DictLists["/api/v1/statements/"+statement.StatementNum+"/Edit"]=x => new JsonObject {
				["Statement"]=new JsonObject { ["StatementNum"]=statement.StatementNum,["PatNum"]=statement.PatNum,["ETag"]="\"s1\"",["DateSent"]="2026-03-01",["DateRangeFrom"]=null,["DateRangeTo"]=null,["Note"]="Thank you",
					["Mode_"]="Email",["IsSent"]=false,["SuperFamily"]=null,["DocNum"]=null,["StatementType"]="NotSet" },
				["Patient"]=null,["Guarantor"]=new JsonObject { ["PatNum"]=statement.PatNum,["SuperFamily"]=null,["HasSuperBilling"]=false },["SuperHead"]=null,["Document"]=null,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() } };
			StatementEditAnswer statementEditAnswer=BillingReads.GetStatementEdit(statement.StatementNum)!;
			Assert.AreEqual("/statements/"+statement.StatementNum+"/Edit",rig.TakeAsked());
			InWindow(() => new FormStatementOptions(true) { StatementCur=statementEditAnswer.Statement,StatementEditAnswerCur=statementEditAnswer },"FormStatementOptions_Load",form => {
				Assert.AreEqual("Thank you",WindowRig.Get<Control>(form,"textNote").Text);
				Assert.AreEqual("",WindowRig.Get<Control>(form,"textDateEnd").Text);//no last date
			});
			Assert.IsNull(BillingReads.GetStatementEdit(987654),"One that is gone.");
			rig.TakeAsked();
			rig.Practice.DictLists[BILLING]=x => MakeBilling(x);
			JsonObject? jsonObjectSent=null;
			rig.Kit!.Api.Serve(ApiOperations.UpdateStatements,call => {
				jsonObjectSent=call.Body as JsonObject;
				return new JsonObject { ["Updated"]=new JsonArray(),["NotUpdated"]=new JsonArray() };
			});
			List<Statement> listStatements=BillingReads.GetChosen(new[] { "Birch","Cedar" }.Select(x => _dictStatements[x].StatementNum).ToList());
			InWindow(() => new FormStatementOptions(true) { ListStatements=listStatements },"FormStatementOptions_Load",form => {
				WindowRig.Get<Control>(form,"textNote").Text="Please call us";
				WindowRig.Get<Control>(form,"textDateStart").Text="";
				WindowRig.Call(form,"SaveToDb");
			});
			JsonObject jsonObjectChanges=jsonObjectSent!["Changes"]!.AsObject();
			Assert.AreEqual(2,jsonObjectSent["StatementNums"]!.AsArray().Count);
			Assert.AreEqual("Please call us",(string?)jsonObjectChanges["Note"]);
			Assert.IsFalse(jsonObjectChanges.ContainsKey("Mode_"),"Mail and electronic: each keeps its own.");
			Assert.IsTrue(jsonObjectChanges.ContainsKey("DateRangeFrom") && jsonObjectChanges["DateRangeFrom"]==null,"Emptied: no first date.");
			Assert.IsFalse(jsonObjectChanges.ContainsKey("IsSinceBalZero"));
			//What the window showed for both and was left so is not sent: one that was sent meanwhile stays sent.
			Assert.AreEqual("DateRangeFrom,Note",string.Join(",",jsonObjectChanges.Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal)));
			jsonObjectSent=null;
			InWindow(() => new FormStatementOptions(true) { ListStatements=listStatements },"FormStatementOptions_Load",form => WindowRig.Call(form,"SaveToDb"));
			Assert.IsNull(jsonObjectSent,"Nothing was changed.");
		}
	}
}
