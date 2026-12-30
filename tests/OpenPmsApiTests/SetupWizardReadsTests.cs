// READS-SETUP (docs/port-notes/READS-SETUP.md): the windows that need payroll and tax numbers, which the lists in memory from the OpenPMS API come without: the Setup Wizard, its pages for providers and employees, and
// Employees. How often each asks, that the window's own thread doesn't wait, and what staff see without an answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDental.User_Controls.SetupWizard;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Employee=OpenPmsDentalBusiness.Employee;
using Provider=OpenPmsDentalBusiness.Provider;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SetupWizardReadsTests {
		private const string PROVIDERS="/api/v1/providers";
		private const string EMPLOYEES="/api/v1/employees";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			ScratchDb.Create(_dbName);
			Crud.ProviderCrud.Insert(new Provider { Abbr="ALEX",FName="Alex",LName="Sampleton",Suffix="DMD",SSN="000001234",NationalProvID="1234567893" });
			Crud.EmployeeCrud.Insert(new Employee { FName="Robin",LName="Sampleton",PayrollID="P-1" });
			Crud.EmployeeCrud.Insert(new Employee { FName="Kim",LName="Placeholder",PayrollID="P-2" });
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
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

		private static ListWindowRig MakeRig(bool isApi) {
			ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.ReferenceData,isApi);
			if(isApi) {
				List<JsonObject> listProviders=Crud.ProviderCrud.SelectMany("SELECT * FROM provider").ConvertAll(x => ApiRowValues.ToJson(ApiRowTables.Get<Provider>(),x));
				List<JsonObject> listEmployees=Crud.EmployeeCrud.SelectMany("SELECT * FROM employee").ConvertAll(x => ApiRowValues.ToJson(ApiRowTables.Get<Employee>(),x));
				rig.Practice.DictLists[PROVIDERS]=x => ListsPractice.MakePage(x,listProviders);
				rig.Practice.DictLists[EMPLOYEES]=x => ListsPractice.MakePage(x,listEmployees);
			}
			return rig;
		}

		private static int Count(ListWindowRig rig,string path) => rig.Kit!.Server.GetRequests().Count(x => x.PathAndQuery.Split('?')[0]==path);

		///<summary>A page of the wizard in a window.</summary>
		private static Form Host(Control control) {
			Form form=new Form { ClientSize=control.Size };
			form.Controls.Add(control);
			return form;
		}

		///<summary>The row for the providers and the one of its category need the same status, so they are asked for once.</summary>
		[TestMethod]
		public void TheWizard_AsksForTheProvidersOnce() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeRig(i==1);
				CollectionAssert.AreEqual(Array.Empty<string>(),ListWindowRig.InWindow(() => new FormSetupWizard(),"FormSetupWizard_Load",
					form => arrayTexts[i]=string.Join("\n",ListWindowRig.GetRows(WindowRig.Get<GridOD>(form,"gridMain")))));
				if(i==1) {
					Assert.AreEqual(1,Count(rig,PROVIDERS));
				}
			}
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.Contains(arrayTexts[1],"Providers|");
		}

		[TestMethod]
		public void TheWizard_WithoutAnAnswer_SaysSoOnce_AndShowsWhatIsInMemory() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.IsDown=true;
			List<string> listShown=ListWindowRig.InWindow(() => new FormSetupWizard(),"FormSetupWizard_Load",
				form => Assert.AreEqual(1,ListWindowRig.GetRows(WindowRig.Get<GridOD>(form,"gridMain")).Count(x => x.TrimStart().StartsWith("Providers|",StringComparison.Ordinal))));
			Assert.AreEqual(1,listShown.Count,string.Join(" | ",listShown));
		}

		[TestMethod]
		public void ThePages_AskOnceEach_AndShowTheNumbers() {
			foreach(bool isApi in new[] { false,true }) {
				using ListWindowRig rig=MakeRig(isApi);
				List<string> listShown=WindowRig.Run(() => {
					foreach((Control control,string number,string path) in new (Control,string,string)[] { (new UserControlSetupWizProvider(),"000001234",PROVIDERS),(new UserControlSetupWizEmployee(),"P-1",EMPLOYEES) }) {
						using Form form=Host(control);
						WindowRig.Call(control,control.GetType().Name+"_Load");
						StringAssert.Contains(string.Join("\n",ListWindowRig.GetRows(WindowRig.Get<GridOD>(control,"gridMain"))),number);
						if(isApi) {
							Assert.AreEqual(1,Count(rig,path),path);
						}
					}
				});
				Assert.AreEqual("",string.Join(" | ",listShown));
			}
		}

		///<summary>The reason, and not also that there are no employees.</summary>
		[TestMethod]
		public void ThePages_WithoutAnAnswer_SayWhyOnce() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.IsDown=true;
			foreach(Func<Control> func in new Func<Control>[] { () => new UserControlSetupWizProvider(),() => new UserControlSetupWizEmployee() }) {
				List<string> listShown=WindowRig.Run(() => {
					Control control=func();
					using Form form=Host(control);
					WindowRig.Call(control,control.GetType().Name+"_Load");
				});
				Assert.AreEqual(1,listShown.Count,string.Join(" | ",listShown));
				Assert.IsFalse(listShown[0].Contains("no valid",StringComparison.Ordinal),listShown[0]);
			}
		}

		[TestMethod]
		public void Employees_AskWhenTheyOpen_AndNotForTheFilters_AndStayWithoutAnAnswer() {
			using ListWindowRig rig=MakeRig(isApi:true);
			List<string> listShown=ListWindowRig.InWindow(() => new FormEmployeeSelect(),"FormEmployeeSelect_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				int countRows=grid.ListGridRows.Count;
				Assert.IsTrue(countRows>0);
				WindowRig.Call(form,"checkHidden_CheckedChanged");
				Assert.AreEqual(1,Count(rig,EMPLOYEES));
				rig.Practice.IsDown=true;
				WindowRig.Call(form,"ReadEmployees");
				WindowRig.Call(form,"FillGrid");
				Assert.AreEqual(countRows,grid.ListGridRows.Count);
			});
			Assert.AreEqual(1,listShown.Count,string.Join(" | ",listShown));
		}

		///<summary>With the lists from the database nothing waits: the action runs at once on the window's thread, without a progress window; else behind one.</summary>
		[TestMethod]
		public void OnlyWhatTheApiIsAskedFor_HasAProgressWindow() {
			foreach(bool isApi in new[] { false,true }) {
				using ListWindowRig rig=MakeRig(isApi);
				WindowRig.Run(() => {
					int threadOfAction=0;
					Assert.IsTrue(ApiListWindow.TryReadWhole(null,() => threadOfAction=Environment.CurrentManagedThreadId));
					Assert.AreEqual(!isApi,threadOfAction==Environment.CurrentManagedThreadId);
				});
			}
		}
	}
}
