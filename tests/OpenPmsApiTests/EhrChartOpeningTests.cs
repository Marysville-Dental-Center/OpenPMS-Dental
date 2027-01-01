// HALF-FILLED: Edit Vaccine and Edit Care Plan read from the server while they are filled. With the server away in that moment the boxes stood there empty, and Save, once the server was back, stored them so.
// Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EhrChartOpeningTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Clinical;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private static B.EhrCarePlan NewCarePlan() {
			return new B.EhrCarePlan { EhrCarePlanNum=3,PatNum=5,DatePlanned=new DateTime(2026,12,1),SnomedEducation="311401005",Instructions="Sample" };
		}

		[TestMethod]
		[Timeout(120000)]
		[DataRow(true)]
		[DataRow(false)]
		public void OpenedWithTheServerAway_SaysSo_AndCloses(bool isVaccine) {
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=isVaccine ? (Form)new FormEhrVaccinePatEdit { VaccinePatCur=new B.VaccinePat { VaccinePatNum=3,PatNum=5,LotNumber="Sample",Note="Sample" } }
					: new FormEhrCarePlanEdit(NewCarePlan());
				formShown.ShowInTaskbar=false;
				Assert.AreEqual(DialogResult.Cancel,formShown.ShowDialog(form));
				return Task.CompletedTask;
			});
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.AreNotEqual(0,_kit.Server.GetRequests().Count,"It asked.");
			Assert.AreEqual(0,_kit.Server.GetRequests().Count(x => x.Method!="GET"));
		}

		///<summary>It stopped at the code, before the instructions were shown; with another goal chosen, Save stored them empty.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ACarePlanWhoseGoalIsNotInTheListAnyMore_ShowsItsInstructions() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.Snomed>();
			_kit.Server.Rows=new FakeRowsApi(apiRowTable);
			_kit.Server.Rows.Add(apiRowTable,new JsonObject { ["SnomedCode"]="195967001",["Description"]="Another one" });
			string instructions="";
			string goal="not shown";
			ApiSendAsyncTests.RunInWindow(form => {
				using FormEhrCarePlanEdit formEhrCarePlanEdit=new FormEhrCarePlanEdit(NewCarePlan());
				formEhrCarePlanEdit.ShowInTaskbar=false;
				formEhrCarePlanEdit.Shown+=(senderShown,eventArgs) => {
					instructions=formEhrCarePlanEdit.Controls.Find("textInstructions",searchAllChildren:true).Single().Text;
					goal=formEhrCarePlanEdit.Controls.Find("textSnomedGoal",searchAllChildren:true).Single().Text;
					formEhrCarePlanEdit.DialogResult=DialogResult.Cancel;
				};
				formEhrCarePlanEdit.ShowDialog(form);
				return Task.CompletedTask;
			});
			Assert.AreEqual("Sample",instructions);
			Assert.AreEqual("",goal);
			Assert.AreEqual("",string.Join(" | ",_kit.ListShown));
			Assert.AreNotEqual(0,_kit.Server.GetRequests().Count,"It asked.");
		}
	}
}
