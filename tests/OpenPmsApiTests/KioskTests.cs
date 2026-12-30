// READS-FORMS (docs/port-notes/READS-FORMS.md, section 7): the kiosk and the kiosk manager through the OpenPMS API: who is on a kiosk, what is shown, what each button sends, a kiosk that was removed, a lost
// connection and the password, which comes to no computer. No database exists here, so a question that is still asked there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class KioskTests {
		private const long KIOSK=1;
		private FormsKit _formsKit=null!;
		private readonly List<FrontdeskKiosk> _listKiosks=new List<FrontdeskKiosk>();
		///<summary>The sheets that wait, by patient.</summary>
		private readonly Dictionary<long,List<string>> _dictForms=new Dictionary<long,List<string>>();
		private string _password="";
		private bool _isNameInUse;

		[TestInitialize]
		public void TestInitialize() {
			_formsKit=new FormsKit();
			CodeBase.ODBuild.IsUnitTest=false;//the rig closes each question; the kit puts it back
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			FakeSetupListsApi api=_formsKit.Api;
			api.Serve(ApiOperations.OpenFrontdeskKiosk,call => {
				if(_isNameInUse) {
					_isNameInUse=false;
					throw new FakeSetupListsApi.Refusal(409,"name_in_use","Another kiosk has the name.");
				}
				_listKiosks.Add(Make(KIOSK,(string)call.Body["ComputerName"]!,(string)call.Body["KioskName"]!));
				return ToJson(_listKiosks.Last());
			});
			api.Serve(ApiOperations.GetFrontdeskKiosk,call => ToJson(Find(call)));
			api.Serve(ApiOperations.CloseFrontdeskKiosk,call => {
				_listKiosks.Remove(Find(call));
				return null;
			});
			api.Serve(ApiOperations.LoadFrontdeskKiosk,call => {
				Load(Find(call),(long)call.Body["PatNum"]!);
				return ToJson(Find(call));
			});
			api.Serve(ApiOperations.ClearFrontdeskKiosk,call => {
				FrontdeskKiosk frontdeskKiosk=Find(call);
				if(frontdeskKiosk.Patient?.PatNum==(long)call.Body["PatNum"]!) {
					frontdeskKiosk.Patient=null;
					frontdeskKiosk.Forms.Clear();
				}
				return ToJson(frontdeskKiosk);
			});
			api.Serve(ApiOperations.ListFrontdeskKiosks,call => SetupListCalls.ToBody(new FrontdeskKioskList { Items=_listKiosks,HasClosePassword=_password!="",ServerDateTime=DateTimeOffset.UtcNow }));
			api.Serve(ApiOperations.CheckFrontdeskKioskPassword,call => new JsonObject { ["IsRight"]=_password=="" || call.Body["Password"]!.GetValue<string>()==_password });
			api.Serve(ApiOperations.GetPatientKioskForms,call => SetupListCalls.ToBody(new PatientKioskForms { PatNum=long.Parse(call.Values[0]),
				Forms=GetForms(long.Parse(call.Values[0])).Select((x,i) => new PatientKioskFormsFormsItem { SheetNum=100+i,Description=x,SheetType="PatientForm",ShowInTerminal=i+1 }).ToList() }));
			_dictForms[10]=new List<string> { "Registration","Health questions" };
			_dictForms[11]=new List<string> { "Consent" };
		}

		[TestCleanup]
		public void TestCleanup() {
			FormOpenDental.PatNumCur=0;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_formsKit.Dispose();
		}

		#region The stand-in
		private static JsonNode ToJson(FrontdeskKiosk frontdeskKiosk) => SetupListCalls.ToBody(frontdeskKiosk);//with its nulls, as the service answers

		private FrontdeskKiosk Find(FakeSetupListsApi.Call call) => _listKiosks.Find(x => x.KioskNum==long.Parse(call.Values[0]))??throw new FakeSetupListsApi.Refusal(404,"not_found","No such item.");

		private List<string> GetForms(long patNum) => _dictForms.GetValueOrDefault(patNum)??new List<string>();

		private static FrontdeskKiosk Make(long kioskNum,string computerName,string kioskName) {
			return new FrontdeskKiosk { KioskNum=kioskNum,ComputerName=computerName,KioskName=kioskName,IsSessionOpen=true,DateTimeOpened=DateTimeOffset.UtcNow };
		}

		private void Load(FrontdeskKiosk frontdeskKiosk,long patNum) {
			if(GetForms(patNum).Count==0) {
				throw new FakeSetupListsApi.Refusal(422,"no_forms","No form waits for this patient.");
			}
			frontdeskKiosk.Patient=new FrontdeskKioskPatient { PatNum=patNum,LName="Sample",FName="Pat"+patNum };
			frontdeskKiosk.Forms=GetForms(patNum).Select((x,i) => new FrontdeskKioskFormsItem { SheetNum=100+i,Description=x,ShowInTerminal=i+1 }).ToList();
		}
		#endregion The stand-in

		#region The kiosk
		private static void Call(Form form,string method,params object[] arrayArguments) {
			object[] arguments=arrayArguments.Length>0 ? arrayArguments : new object[] { form,EventArgs.Empty };
			form.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,arguments);
		}

		private static void WaitUntil(Func<bool> func,string what) => ListWindowRig.WaitUntil(func,what);

		///<summary>Its own, as Visible is false in a window that isn't shown.</summary>
		private static bool IsVisible(Control control) {
			MethodInfo methodInfo=typeof(Control).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic).Single(x => x.Name=="GetState" && x.GetParameters().Length==1);
			return (bool)methodInfo.Invoke(control,new[] { Enum.Parse(methodInfo.GetParameters()[0].ParameterType,"Visible") })!;
		}

		private static string GetShown(FormTerminal formTerminal) {
			OpenPmsDental.UI.ListBox listForms=WindowRig.Get<OpenPmsDental.UI.ListBox>(formTerminal,"listForms");
			return "Patient "+formTerminal.PatNum+": "+(IsVisible(listForms) ? string.Join(", ",Enumerable.Range(0,listForms.Items.Count).Select(x => listForms.Items.GetTextShowingAt(x))) : "welcome");
		}

		///<summary>The window isn't shown: nobody types here, and the sheets themselves are not served, so that each opening ends with a word.</summary>
		private List<string> InKiosk(Action<FormTerminal,Action<string>> action) {
			_formsKit.ListShown.Clear();
			List<string> listBoxes=WindowRig.Run(() => {
				using FormTerminal formTerminal=new FormTerminal();
				Assert.AreNotEqual(IntPtr.Zero,formTerminal.Handle);
				Call(formTerminal,"FormTerminal_Load");
				Call(formTerminal,"FormTerminal_Shown");
				action(formTerminal,expected => {
					WindowRig.Get<KioskWatch<FrontdeskKiosk>>(formTerminal,"_kioskWatch").Request();//as after an event
					WaitUntil(() => GetShown(formTerminal)==expected,expected+", but "+GetShown(formTerminal));
				});
			});
			return listBoxes.Concat(_formsKit.ListShown).ToList();
		}

		[TestMethod]
		public void TheKiosk_ShowsWhoIsOnIt_AndDoneTakesThemOff_InOneCall() {
			InKiosk((form,waitFor) => {
				waitFor("Patient 0: welcome");
				Load(_listKiosks.Single(),10);
				waitFor("Patient 10: Registration, Health questions");
				_listKiosks.Single().Forms.RemoveAt(0);//somebody deleted it
				waitFor("Patient 10: Health questions");
				Load(_listKiosks.Single(),11);
				waitFor("Patient 11: Consent");
				_formsKit.TakeRequests();
				Call(form,"butDone_Click");
				Assert.AreEqual("Patient 0: welcome",GetShown(form));
				WaitUntil(() => _formsKit.Server.GetRequests().Count==2,"the new state is asked for");
				Assert.AreEqual("{\"PatNum\":11,\"IsDone\":true}",_formsKit.GetBody().ToJsonString());
				_formsKit.AssertRequests("POST /frontdesk/kiosks/1/Clear","GET /frontdesk/kiosks/1");
			});
		}

		///<summary>The next patient could not come, and staff would see one who is not there.</summary>
		[TestMethod]
		public void APatientWithoutForms_IsTakenOff() {
			InKiosk((form,waitFor) => {
				Load(_listKiosks.Single(),10);
				waitFor("Patient 10: Registration, Health questions");
				_listKiosks.Single().Forms.Clear();
				waitFor("Patient 0: welcome");
				WaitUntil(() => _listKiosks.Single().Patient==null,"taken off");
			});
		}

		[TestMethod]
		public void AKioskThatWasRemoved_Closes_AndClosingOneRemovesIt() {
			InKiosk((form,waitFor) => {
				waitFor("Patient 0: welcome");
				_listKiosks.Clear();
				WindowRig.Get<KioskWatch<FrontdeskKiosk>>(form,"_kioskWatch").Request();
				WaitUntil(() => form.IsDisposed,"closed");
				Assert.IsFalse(_formsKit.TakeRequests().Contains("DELETE /frontdesk/kiosks/1"));
			});
			InKiosk((form,waitFor) => {
				Call(form,"panelClose_Click");//no password
				Assert.IsTrue(form.IsDisposed);
				Assert.AreEqual(0,_listKiosks.Count);
			});
		}

		[TestMethod]
		public void WithAPassword_OnlyWhoKnowsIt_ClosesTheKiosk() {
			_password="Sample1";
			InKiosk((form,waitFor) => {
				_formsKit.TakeRequests();
				Call(form,"panelClose_Click");//the box that asks for it is closed
				Assert.IsFalse(form.IsDisposed);
				CollectionAssert.Contains(_formsKit.TakeRequests(),"POST /frontdesk/kiosks/CheckPassword");
				Assert.IsFalse(Kiosks.IsRightPassword("Another"));
				Assert.IsTrue(Kiosks.IsRightPassword("Sample1"));
			});
		}

		[TestMethod]
		public void WithoutAnAnswer_TheKioskSaysThatItIsNotConnected_AndAsksAgain() {
			InKiosk((form,waitFor) => {
				waitFor("Patient 0: welcome");
				Label labelConnection=WindowRig.Get<Label>(form,"labelConnection");
				_formsKit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(503,"unavailable","Not now.");
				WindowRig.Get<KioskWatch<FrontdeskKiosk>>(form,"_kioskWatch").Request();
				WaitUntil(() => IsVisible(labelConnection),"not connected");
				Load(_listKiosks.Single(),10);
				Call(form,"timer1_Tick");
				WaitUntil(() => !IsVisible(labelConnection) && form.PatNum==10,"connected again");
			});
		}

		[TestMethod]
		public void ANameInUse_IsAskedForAgain() {
			_isNameInUse=true;
			List<string> listShown=InKiosk((form,waitFor) => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));//the box that asks for a name is closed
			Assert.AreEqual(1,listShown.Count,string.Join(" / ",listShown));
			Assert.AreEqual(0,_listKiosks.Count);
		}

		///<summary>Of Patient Forms: it is on no list, and opens and closes nothing at the API.</summary>
		[TestMethod]
		public void TheKioskOnThisComputer_HasThePatientsForms() {
			WindowRig.Run(() => {
				using FormTerminal formTerminal=new FormTerminal { IsSimpleMode=true,PatNum=10 };
				Assert.AreNotEqual(IntPtr.Zero,formTerminal.Handle);
				Call(formTerminal,"FormTerminal_Load");
				Call(formTerminal,"FormTerminal_Shown");
				Assert.AreEqual("Patient 10: Registration, Health questions",GetShown(formTerminal));
				_formsKit.AssertRequests("GET /patients/10/KioskForms","GET /sheets/100/Whole");
			});
		}
		#endregion The kiosk

		#region The manager
		private static string GetShown(FormTerminalManager formTerminalManager) {
			OpenPmsDental.UI.ListBox listSheets=WindowRig.Get<OpenPmsDental.UI.ListBox>(formTerminalManager,"listSheets");
			return string.Join("\n",ListWindowRig.GetRows(WindowRig.Get<GridOD>(formTerminalManager,"gridMain")))+"\n"+WindowRig.Get<Label>(formTerminalManager,"labelPatient").Text+": "
				+string.Join(", ",Enumerable.Range(0,listSheets.Items.Count).Select(x => listSheets.Items.GetTextShowingAt(x)));
		}

		private List<string> InManager(Action<FormTerminalManager,Action<string>> action) {
			_formsKit.ListShown.Clear();
			List<string> listBoxes=WindowRig.Run(() => {
				using FormTerminalManager formTerminalManager=new FormTerminalManager(isSetupMode:true);
				Assert.AreNotEqual(IntPtr.Zero,formTerminalManager.Handle);
				Call(formTerminalManager,"FormTerminalManager_Load");
				action(formTerminalManager,expected => WaitUntil(() => GetShown(formTerminalManager)==expected,expected+"\nbut\n"+GetShown(formTerminalManager)));
			},_ => false);
			return listBoxes.Concat(_formsKit.ListShown).ToList();
		}

		private static void Click(FormTerminalManager formTerminalManager,int row,int column) {
			GridCell gridCell=WindowRig.Get<GridOD>(formTerminalManager,"gridMain").ListGridRows[row].Cells[column];
			((EventHandler)gridCell.ClickEvent)(formTerminalManager,EventArgs.Empty);
		}

		[TestMethod]
		public void TheManager_ShowsTheKiosks_AndLoadsClearsAndDeletes() {
			_listKiosks.Add(Make(1,"ROOM-1","Front"));
			_listKiosks.Add(Make(2,"ROOM-2","Back"));
			Load(_listKiosks[1],11);
			Patient patient=new Patient { PatNum=10,LName="Sample",FName="Pat10" };
			typeof(Patient).GetFields(BindingFlags.Public|BindingFlags.Instance).Where(x => x.FieldType==typeof(string) && x.GetValue(patient)==null).ToList().ForEach(x => x.SetValue(patient,""));
			_formsKit.Api.Serve(ApiRowTables.Get<Patient>().List!,call => ListsPractice.MakePage(call.Query,new List<JsonObject> { ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),patient) }));
			FormOpenDental.PatNumCur=10;
			InManager((form,waitFor) => {
				GridOD gridMain=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => gridMain.ListGridRows.Count==2,"the kiosks");
				gridMain.SetSelected(0,true);
				Call(form,"gridMain_SelectionCommitted");
				waitFor("ROOM-1|Front|Standby||Load|Delete\nROOM-2|Back|Standby|Sample, Pat11|Clear|Delete\nSample, Pat10: Registration, Health questions");
				Click(form,0,4);
				waitFor("ROOM-1|Front|Standby|Sample, Pat10|Clear|Delete\nROOM-2|Back|Standby|Sample, Pat11|Clear|Delete\nSample, Pat10: Registration, Health questions");
				gridMain.SetAll(false);
				gridMain.SetSelected(1,true);
				Call(form,"gridMain_SelectionCommitted");
				waitFor("ROOM-1|Front|Standby|Sample, Pat10|Clear|Delete\nROOM-2|Back|Standby|Sample, Pat11|Clear|Delete\nSample, Pat11: Consent");
			});
		}

		///<summary>The rig closes the question, which is No.</summary>
		[TestMethod]
		public void TheManager_ClearsAndDeletes_OnlyAfterTheQuestion() {
			_listKiosks.Add(Make(1,"ROOM-1","Front"));
			Load(_listKiosks[0],11);
			List<string> listShown=InManager((form,waitFor) => {
				WaitUntil(() => WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count==1,"the kiosk");
				Click(form,0,4);
				Click(form,0,5);
				Assert.AreEqual(11,_listKiosks.Single().Patient!.PatNum);
			});
			StringAssert.Contains(listShown[0],"A patient is currently using the terminal.");
			StringAssert.Contains(listShown[1],"A row should not be deleted unless");
			Kiosks.Clear(1,12);
			Assert.AreEqual(11,_listKiosks.Single().Patient!.PatNum,"Somebody else is on it by now.");
			Kiosks.Clear(1,11);
			Assert.IsNull(_listKiosks.Single().Patient);
			Kiosks.Close(1);
			Kiosks.Close(1);//gone already
			Assert.IsNull(Kiosks.Clear(1,11));
		}

		///<summary>A blank box keeps it, and the window never shows it.</summary>
		[TestMethod]
		public void TheManager_SaysThatThereIsAPassword_AndClearTakesItAway() {
			_password="Sample1";
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Preferences;//the kit takes it back
			List<string> listSaved=new List<string>();
			_formsKit.Api.Serve(ApiOperations.SavePreferences,call => {
				listSaved.Add(call.Body.ToJsonString());
				throw new FakeSetupListsApi.Refusal(503,"unavailable","Not now.");//what comes after a save is of the preferences' own tests
			});
			InManager((form,waitFor) => {
				Label labelPasswordStored=WindowRig.Get<Label>(form,"_labelPasswordStored");
				WaitUntil(() => labelPasswordStored.Text=="Saved. Blank keeps it.","the password");
				Assert.IsTrue((bool)typeof(FormTerminalManager).GetMethod("SavePassword",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,null)!);
				Assert.AreEqual(0,listSaved.Count);
				typeof(Control).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(WindowRig.Get<Control>(form,"_butClearPassword"),new object[] { EventArgs.Empty });
				Assert.AreEqual("Cleared when you save.",labelPasswordStored.Text);
				Assert.IsFalse((bool)typeof(FormTerminalManager).GetMethod("SavePassword",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,null)!);
				StringAssert.Contains(listSaved.Single(),"TerminalClosePassword");
				typeof(FormTerminalManager).GetField("_isPasswordCleared",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(form,false);//its closing saves too
			});
		}
		#endregion The manager

		///<summary>Account, Chart and Family ask it before patient information is edited. No database exists here.</summary>
		[TestMethod]
		public void APatientOnAKiosk_CanBeEdited_AndNothingIsAsked() {
			_listKiosks.Add(Make(1,"ROOM-1","Front"));
			Load(_listKiosks[0],11);
			Assert.IsFalse(TerminalActives.PatIsInUse(11));
			_formsKit.AssertRequests();
		}

		///<summary>Done was pressed while an answer was on its way: that patient is not shown once more.</summary>
		[TestMethod]
		public void AnAnswerFromBeforeAChange_IsNotShown() {
			List<string> listShown=new List<string>();
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			int count=0;
			using KioskWatch<string> kioskWatch=new KioskWatch<string>("Test",null,() => {
				string answer="answer "+Interlocked.Increment(ref count);
				manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
				return answer;
			},x => listShown.Add(x!),_ => { },_ => true,x => x());
			kioskWatch.Request();
			Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref count)==1,TimeSpan.FromSeconds(20)));
			kioskWatch.RequestAfterChange();
			manualResetEventSlim.Set();
			Assert.IsTrue(SpinWait.SpinUntil(() => listShown.Count>0,TimeSpan.FromSeconds(20)));
			CollectionAssert.AreEqual(new[] { "answer 2" },listShown);
		}
	}
}
