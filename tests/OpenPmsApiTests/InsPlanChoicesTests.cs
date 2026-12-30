// READS-INS, piece 1 (docs/port-notes/READS-INS.md): Select Insurance Plan over the stand-in API: one question for the patient, the rows it shows, the only coverage chosen without asking, a plan that
// is gone, and no answer. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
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
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsPlanChoicesTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string PATH="/patients/5/InsPlansToChoose";
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private int _status=200;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => _status==200 ? _api.Answer(x) : new FakeRawAnswer { Status=_status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=_status,["code"]="unavailable" }.ToJsonString()) };
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		#region The stand-in
		private static JsonObject MakeSub(long insSubNum,string lName,bool isOfPatient,int patPlanCount,string? dateEffective=null,bool isPlanGone=false) {
			return new JsonObject { ["InsSubNum"]=insSubNum,["PlanNum"]=insSubNum*10,["Subscriber"]=insSubNum+100,
				["SubscriberName"]=lName=="" ? null : new JsonObject { ["PatNum"]=insSubNum+100,["LName"]=lName,["FName"]="Sam",["Preferred"]="Al",["MiddleI"]="Q" },
				["CarrierNum"]=isPlanGone ? null : (JsonNode)3,["CarrierName"]=isPlanGone ? "" : "Synthetic Dental "+insSubNum,["ClaimFormNum"]=isPlanGone ? null : (JsonNode)(insSubNum+1000),
				["IsMedical"]=insSubNum==2,["DateEffective"]=dateEffective,["DateTerm"]=dateEffective==null ? null : "2026-12-31",["IsOfPatient"]=isOfPatient,["PatPlanCount"]=patPlanCount,
				["IsPlanGone"]=isPlanGone,["IsPlanHidden"]=false };
		}

		private static JsonObject MakePatPlan(long insSubNum,int ordinal,string relationship="Child") {
			return new JsonObject { ["PatPlanNum"]=insSubNum+200,["Ordinal"]=ordinal,["InsSubNum"]=insSubNum,["Relationship"]=relationship };
		}

		private void Serve(JsonObject[] arrayPatPlans,params JsonObject[] arrayInsSubs) {
			_api.DictAnswers[PATH]=new JsonObject { ["PatNum"]=5,["PatPlans"]=new JsonArray(arrayPatPlans),["InsSubs"]=new JsonArray(arrayInsSubs),
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5) },["ServerDateTime"]="2026-09-01T09:00:00-07:00" };
		}
		#endregion The stand-in

		#region The window
		private static void Run(Action<FormInsPlanSelectFam> actionBefore,Action<FormInsPlanSelectFam> action) {
			ApiSendAsyncTests.RunInWindow(form => {
				using FormInsPlanSelectFam formInsPlanSelectFam=new FormInsPlanSelectFam(5);
				actionBefore(formInsPlanSelectFam);
				formInsPlanSelectFam.ShowInTaskbar=false;
				formInsPlanSelectFam.Opacity=0;
				formInsPlanSelectFam.Show(form);
				action(formInsPlanSelectFam);
				return Task.CompletedTask;
			});
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static void Click(Form form,string method) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,new object?[] { form,EventArgs.Empty });
		}

		private static string GetRows(Form form) => string.Join(" / ",Get<GridOD>(form,"gridMain").ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))));
		#endregion The window

		[TestMethod]
		public void Opening_IsOneQuestion_AndShowsThePatientsOwnFirst_ThenAll() {
			Serve(new[] { MakePatPlan(1,1),MakePatPlan(2,2) },MakeSub(1,"Sampleton",true,3),MakeSub(4,"",false,0),MakeSub(2,"Example",true,1,"2026-01-15"));
			Run(x => Assert.IsNull(x.InsPlanChoiceSelected,"Two coverages: somebody has to choose."),formInsPlanSelectFam => {
				string date=new DateTime(2026,1,15).ToString("d");
				string own1="Sampleton, 'Al' Sam Q|Synthetic Dental 1|||3";
				string own2="Example, 'Al' Sam Q|Synthetic Dental 2|"+date+"|"+new DateTime(2026,12,31).ToString("d")+"|1";
				Assert.AreEqual(own1+" / "+own2,GetRows(formInsPlanSelectFam));
				Get<OpenPmsDental.UI.CheckBox>(formInsPlanSelectFam,"checkShowPlansNotInUse").Checked=true;
				Click(formInsPlanSelectFam,"checkPlansNotInUse_Click");
				Assert.AreEqual(own1+" / |Synthetic Dental 4|||0 / "+own2,GetRows(formInsPlanSelectFam));
				Get<GridOD>(formInsPlanSelectFam,"gridMain").SetSelected(2,true);
				Click(formInsPlanSelectFam,"butOK_Click");
				Assert.AreEqual(DialogResult.OK,formInsPlanSelectFam.DialogResult);
				InsPlanChoice insPlanChoice=formInsPlanSelectFam.InsPlanChoiceSelected;
				Assert.AreEqual("2 20 1002 True",insPlanChoice.InsSubNum+" "+insPlanChoice.PlanNum+" "+insPlanChoice.ClaimFormNum+" "+insPlanChoice.IsMedical);
				Click(formInsPlanSelectFam,"butNone_Click");
				Assert.IsNull(formInsPlanSelectFam.InsPlanChoiceSelected);
			});
			Assert.AreEqual("GET "+PATH,string.Join(", ",_api.ListAsked.Select(x => x.request)));
			Assert.AreEqual(0,_kit.ListShown.Count);
		}

		///<summary>New Claim, Other: the same question, the patient's own plans first by their order, and what the claim takes of the one that is chosen.</summary>
		[TestMethod]
		public void NewClaimOther_ShowsThemByTheirOrder() {
			Serve(new[] { MakePatPlan(1,2),MakePatPlan(2,1),MakePatPlan(3,3) },MakeSub(4,"",false,0),MakeSub(1,"Sampleton",true,3),MakeSub(2,"Example",true,1),MakeSub(3,"Third",true,1,isPlanGone:true));
			ApiSendAsyncTests.RunInWindow(form => {
				using FormClaimCreate formClaimCreate=new FormClaimCreate(5) { ShowInTaskbar=false,Opacity=0 };
				formClaimCreate.Show(form);
				string own="Pri|Example, 'Al' Sam Q|Synthetic Dental 2|| / Sec|Sampleton, 'Al' Sam Q|Synthetic Dental 1|| / Other|Third, 'Al' Sam Q|||";
				Assert.AreEqual(own,GetRows(formClaimCreate));
				Get<OpenPmsDental.UI.CheckBox>(formClaimCreate,"checkShowPlansNotInUse").Checked=true;
				Click(formClaimCreate,"checkPlansNotInUse_Click");
				Assert.AreEqual(own+" / Not Used||Synthetic Dental 4||",GetRows(formClaimCreate));
				Get<OpenPmsDental.UI.ListBox>(formClaimCreate,"listRelat").SelectedIndex=(int)B.Relat.Child;
				Get<GridOD>(formClaimCreate,"gridMain").SetSelected(0,true);
				Click(formClaimCreate,"butOK_Click");
				Assert.AreEqual((DialogResult.OK,2L,20L,B.Relat.Child),(formClaimCreate.DialogResult,formClaimCreate.InsSubSelected.InsSubNum,formClaimCreate.InsPlanSelected.PlanNum,formClaimCreate.RelatPat));
				return Task.CompletedTask;
			});
			Assert.AreEqual("GET "+PATH,string.Join(", ",_api.ListAsked.Select(x => x.request)));
		}

		[TestMethod]
		public void OnlyCoverage_IsChosenBeforeTheWindowIsShown() {
			Serve(new[] { MakePatPlan(2,1,"Spouse") },MakeSub(1,"Sampleton",false,3),MakeSub(2,"Example",true,1));
			InsPlanChoices insPlanChoices=InsPlanChoices.Read(5);
			Assert.AreEqual(2,insPlanChoices.Only!.InsSubNum);
			Assert.AreEqual(B.Relat.Spouse,insPlanChoices.RelatOfOnly);
			Serve(new[] { MakePatPlan(9,1,"Spouse") },MakeSub(1,"Sampleton",false,3));
			insPlanChoices=InsPlanChoices.Read(5);
			Assert.IsNull(insPlanChoices.Only,"Its subscription is gone.");
			Assert.AreEqual(B.Relat.Self,insPlanChoices.RelatOfOnly);
			Serve(Array.Empty<JsonObject>(),MakeSub(1,"Sampleton",false,3));
			Assert.IsNull(InsPlanChoices.Read(5).Only);
		}

		[TestMethod]
		public void PlanThatIsGone_IsShown_AndCannotBeChosen() {
			Serve(new[] { MakePatPlan(1,1) },MakeSub(1,"Sampleton",true,1,isPlanGone:true));
			Run(x => Assert.IsNull(x.InsPlanChoiceSelected),formInsPlanSelectFam => {
				Assert.AreEqual("Sampleton, 'Al' Sam Q||||1",GetRows(formInsPlanSelectFam));
				Get<GridOD>(formInsPlanSelectFam,"gridMain").SetSelected(0,true);
				Click(formInsPlanSelectFam,"butOK_Click");
				Assert.AreEqual(DialogResult.None,formInsPlanSelectFam.DialogResult);
				Assert.IsNull(formInsPlanSelectFam.InsPlanChoiceSelected);
			});
			StringAssert.Contains(_kit.ListShown.Single(),"no longer exists");
		}

		[TestMethod]
		public void NoAnswer_IsSaid_AndTheWindowClosesWithCancel() {
			_status=503;
			Run(x => Assert.IsNull(x.InsPlanChoiceSelected),x => Assert.AreEqual(DialogResult.Cancel,x.DialogResult));
			Assert.AreEqual(1,_kit.ListShown.Count);
			_status=200;
			Serve(new[] { MakePatPlan(1,1,"Cousin") },MakeSub(1,"Sampleton",true,1));
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => InsPlanChoices.Read(5)).Code,"A relationship that the program does not know");
		}
	}
}
