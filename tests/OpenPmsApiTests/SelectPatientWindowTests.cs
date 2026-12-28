// READS-S1 (docs/specs/api-reads.md, section 15.4; docs/port-notes/READS-S1.md): Select Patient itself, with a scratch database for its lists and the stand-in of the API for the patients: it opens before
// the patients are there, nobody is opened from an old list, pages and Get All, and what it says without an answer. Opt-in pictures at 100% and 150%: OPMS_SELECTPATIENT_GALLERY names the folder.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SelectPatientWindowTests {
		private const string VARIABLE_FOLDER="OPMS_SELECTPATIENT_GALLERY";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;

		#region The practice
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
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			for(int i=1;i<=45;i++) {
				OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { LName="Sample"+i.ToString("00"),FName="Sam",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,3,4) });
			}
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
		#endregion The practice

		#region The rig
		private sealed class Rig:IDisposable {
			private readonly ReadRig? _readRig;
			public readonly PatientSearchPractice? Practice;
			public readonly FrmPatientSelect Frm=new FrmPatientSelect();
			public readonly WpfControls.UI.Grid Grid;

			public Rig(bool isApi,int countPatients=45,Action<FrmPatientSelect>? actionBefore=null,bool isRefreshing=true) {
				if(isApi) {
					_readRig=new ReadRig();
					Practice=new PatientSearchPractice(_readRig.Server,countPatients);
					ApiRows.FuncGetSessionOverride=() => _readRig.Session;
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
				}
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				Grid=(WpfControls.UI.Grid)Frm.FindName("gridMain");
				ComputerPrefs.LocalComputer.PatSelectSearchMode=isRefreshing ? SearchMode.Default : SearchMode.UseSearchButton;
				actionBefore?.Invoke(Frm);
				WpfGalleryKit.RaiseLoad(Frm);
			}

			public WpfControls.UI.TextBox LName => (WpfControls.UI.TextBox)Frm.FindName("textLName");
			public WpfControls.UI.Label Notice => (WpfControls.UI.Label)Frm.FindName("labelNotice");
			public WpfControls.UI.Label Count => (WpfControls.UI.Label)Frm.FindName("labelMatchingRecords");
			public bool IsNextEnabled => ((WpfControls.UI.Button)Frm.FindName("butNext")).IsEnabled;
			///<summary>Enter opens the selected patient; else it searches.</summary>
			public bool IsEnterOpening => (bool)typeof(FrmPatientSelect).GetField("_isGridRefreshed",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(Frm)!;
			public List<PatientSearch> Asked => PatientSearchPractice.GetAsked(_readRig!.Server);
			public string[] Names => Grid.ListGridRows.Select(x => x.Cells[0].Text).ToArray();

			public void Click(string handler) {
				typeof(FrmPatientSelect).GetMethod(handler,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Frm,new object?[] { null,handler.EndsWith("CellDoubleClick",StringComparison.Ordinal) ? null : EventArgs.Empty });
			}

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				WaitUntil(() => DateTime.Now>=dateTimeEnd,"the time");
			}

			public void Dispose() {
				Practice?.HoldReads?.Set();
				Click("FrmPatientSelect_FormClosing");
				ApiRows.FuncGetSessionOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_readRig?.Dispose();
			}
		}
		#endregion The rig

		///<summary>The same rows, cell by cell, from the database and from the answer.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheList_IsTheSame_BothWays() {
			WpfGalleryKit.RunSta(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					if(isApi) {//with the numbers of the database
						rig.Practice!.ListRows.Clear();
						foreach(Patient patient in OpenPmsDentalBusiness.Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE LName LIKE 'Sample%'")) {
							PatientSearchRow patientSearchRow=PatientSearchPractice.MakeRow(patient.PatNum,patient.LName);
							patientSearchRow.HmPhone="";
							patientSearchRow.Age=Patients.DateToAge(patient.Birthdate);
							rig.Practice.ListRows.Add(patientSearchRow);
						}
					}
					rig.LName.Text="Sample";
					rig.Click("butSearch_Click");
					rig.WaitUntil(() => rig.IsEnterOpening && rig.Grid.ListGridRows.Count==40,"the list");
					listTexts.Add(string.Join("\n",rig.Grid.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))))+"\n"+rig.Count.Text+" "+rig.IsNextEnabled+" "+rig.Grid.GetSelectedIndex());
				}
				StringAssert.Contains(listTexts[0],"Sample40");
				Assert.AreEqual(listTexts[0],listTexts[1]);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheWindow_OpensBeforeThePatientsAreThere_WithOneCall() {
			WpfGalleryKit.RunSta(() => {
				using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
				using Rig rig=new Rig(isApi:true,actionBefore:x => {
					x.PatNumInitial=7;
					x.LNameInitial="Sample";
				});
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				PatientSearch patientSearch=rig.Asked.Single();
				Assert.AreEqual("Sample 7 40",patientSearch.LName+" "+patientSearch.InitialPatNum+" "+patientSearch.Limit);
				Assert.AreEqual("Sample",rig.LName.Text);
				Assert.AreEqual(6,rig.Grid.GetSelectedIndex(),"The patient who was open is selected, in the order of the names.");
				rig.Practice!.HoldReads=manualResetEventSlim;
				rig.Click("butSearch_Click");
				Assert.IsFalse(rig.IsEnterOpening,"The answer is not waited for.");
			});
		}

		///<summary>While the list for the letters typed is on its way, nobody is opened from the one before; after a second it is gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void NobodyIsOpened_FromTheListOfTheLettersBefore() {
			WpfGalleryKit.RunSta(() => {
				using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
				using Rig rig=new Rig(isApi:true);
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				rig.Practice!.HoldReads=manualResetEventSlim;
				rig.LName.Text="Sample0001";
				Assert.IsFalse(rig.IsEnterOpening,"Enter searches at once.");
				rig.Click("butSearch_Click");
				rig.Click("butOK_Click");
				rig.Click("gridMain_CellDoubleClick");
				rig.Click("butNext_Click");
				Assert.AreEqual(0,rig.Frm.PatNumSelected);
				Assert.AreEqual(40,rig.Grid.ListGridRows.Count,"It stays for a moment, so that nothing flickers.");
				Assert.IsFalse(rig.Notice.Visible);
				rig.WaitUntil(() => rig.Notice.Visible,"Loading");
				Assert.AreEqual("Loading... 0 ",rig.Notice.Text+" "+rig.Grid.ListGridRows.Count+" "+rig.Count.Text);
				rig.Practice.HoldReads=null;
				manualResetEventSlim.Set();
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				rig.Pump(50);
				Assert.IsFalse(rig.Notice.Visible);
				Assert.AreEqual(10,rig.Names.Length,"00010 to 00019");
				Assert.IsFalse(rig.IsNextEnabled);
				Assert.IsTrue(rig.Asked.All(x => x.Offset==0),"Next did nothing on the old list.");
				rig.Click("butOK_Click");
				Assert.AreEqual(10,rig.Frm.PatNumSelected);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TypedLetters_AreAskedForByThemselves_AndPagesFollow() {
			WpfGalleryKit.RunSta(() => {
				using Rig rig=new Rig(isApi:true,countPatients:80);
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				rig.LName.Text="Sample";
				rig.WaitUntil(() => rig.IsEnterOpening && rig.Asked.Count==2,"the letters");
				Assert.IsTrue(rig.IsNextEnabled);
				rig.Click("butNext_Click");
				rig.WaitUntil(() => rig.IsEnterOpening,"the second page");
				Assert.AreEqual("41 40",rig.Grid.ListGridRows.Count==0 ? "" : rig.Asked.Last().Offset+1+" "+rig.Grid.ListGridRows.Count);
				Assert.IsFalse(rig.IsNextEnabled,"The page is full, and the last one.");
				rig.Click("butPrevious_Click");
				rig.WaitUntil(() => rig.IsEnterOpening,"the first page");
				Assert.IsTrue(rig.IsNextEnabled);
				Assert.AreEqual(4,rig.Asked.Count);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void GetAll_KeepsWhoWasChosen_WhenTheRestComes() {
			WpfGalleryKit.RunSta(() => {
				using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
				using Rig rig=new Rig(isApi:true,countPatients:1500);
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				rig.Practice!.ActionBefore=x => {
					if(x.Offset>0) {
						manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
					}
				};
				rig.Click("butGetAll_Click");
				rig.WaitUntil(() => rig.Grid.ListGridRows.Count==1000,"the first");
				Assert.AreEqual("1000 Records, loading more...",rig.Count.Text);
				rig.Grid.SetSelected(5,true);
				manualResetEventSlim.Set();
				rig.WaitUntil(() => rig.Grid.ListGridRows.Count==1500,"all");
				Assert.AreEqual(5,rig.Grid.GetSelectedIndex());
				Assert.AreEqual("1500 Records Displayed",rig.Count.Text);
				Assert.IsFalse(rig.IsNextEnabled);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void WithoutAnAnswer_TheWindowSaysWhy_AndSearchTriesAgain() {
			WpfGalleryKit.RunSta(() => {
				using Rig rig=new Rig(isApi:true);
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				rig.Practice!.IsDown=true;
				rig.Click("butSearch_Click");
				rig.WaitUntil(() => rig.Notice.Visible && rig.Notice.Text.StartsWith("Patients cannot be searched now.",StringComparison.Ordinal),"the reason");
				Assert.AreEqual(0,rig.Grid.ListGridRows.Count);
				rig.Practice.IsDown=false;
				rig.Click("butSearch_Click");
				rig.WaitUntil(() => rig.IsEnterOpening,"the list");
				rig.Pump(50);
				Assert.IsFalse(rig.Notice.Visible);
			});
		}

		///<summary>Two faults of the window, also with the database: Enter before the pause had passed opened the first of the old list; without Refresh while typing, Next did nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void FromTheDatabase_EnterSearchesAfterALetter_AndNextWorksWithoutRefreshWhileTyping() {
			WpfGalleryKit.RunSta(() => {
				using Rig rig=new Rig(isApi:false,isRefreshing:false);
				rig.LName.Text="Sample";
				rig.Click("butSearch_Click");
				Assert.IsTrue(rig.IsEnterOpening);
				Assert.AreEqual(40,rig.Grid.ListGridRows.Count);
				rig.Click("butNext_Click");
				Assert.AreEqual(5,rig.Grid.ListGridRows.Count,"41 to 45");
				Assert.IsFalse(rig.IsNextEnabled);
				rig.Click("butPrevious_Click");
				Assert.AreEqual(40,rig.Grid.ListGridRows.Count);
				rig.LName.Text="Sample4";
				Assert.IsFalse(rig.IsEnterOpening);
			});
		}

		[TestMethod]
		[Timeout(300000)]
		public void Gallery_SelectPatient_WhileThePatientsAreOnTheirWay() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+VARIABLE_FOLDER+" to a folder.");
			}
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				foreach(float scale in new[] { 1f,1.5f }) {
					foreach(string state in new[] { "list","loading","all-on-the-way","no-answer" }) {
						using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
						using Rig rig=new Rig(isApi:true,countPatients:1500);
						rig.WaitUntil(() => rig.IsEnterOpening,"the list");
						if(state=="loading") {
							rig.Practice!.HoldReads=manualResetEventSlim;
						}
						rig.Practice!.IsDown=state=="no-answer";
						if(state=="all-on-the-way") {
							rig.Practice.ActionBefore=x => {
								if(x.Offset>0) {
									manualResetEventSlim.Wait(TimeSpan.FromSeconds(60));
								}
							};
							rig.Click("butGetAll_Click");
							rig.WaitUntil(() => rig.Grid.ListGridRows.Count==1000,"the first");
						}
						else if(state!="list") {
							rig.LName.Text="Sample";
							rig.Click("butSearch_Click");
							rig.WaitUntil(() => rig.Notice.Visible,"the text");
						}
						WpfGalleryKit.Render(rig.Frm,Path.Combine(folder,"select-patient-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
						manualResetEventSlim.Set();
					}
				}
			});
		}
	}
}
