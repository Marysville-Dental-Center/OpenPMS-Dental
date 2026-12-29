// READS-EDITPAT (docs/specs/api-reads.md, section 15; docs/port-notes/READS-EDITPAT.md): Edit Patient and the referral windows it opens, with a scratch database and the stand-in of the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Employers=OpenPmsDentalBusiness.Employers;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class PatientEditScreenTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static FamilyDb _familyDb=null!;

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
			Cache.Refresh(InvalidType.AllLocal);
			_familyDb=FamilyDb.Fill();
			foreach(string code in new[] { "2106-3","2186-5" }) {
				OpenPmsDentalBusiness.Crud.PatientRaceCrud.Insert(new PatientRace(_familyDb.Anna.PatNum,code));
			}
			FillReferrals();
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

		///<summary>What this thread asks the database.</summary>
		private static List<string> GetCommands(Action action) {
			List<string> listCommands=new List<string>();
			QueryMonitor.Monitor=MakeMonitor(listCommands);
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;
			}
			return listCommands;
		}

		[TestMethod]
		[Timeout(240000)]
		public void Measure() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				RefAttach refAttach=RefAttaches.Refresh(_familyDb.Anna.PatNum)[0];
				void Report(string what,Action actionOpen) {
					actionOpen();//what is read once per start is read
					List<string> listCommands=GetCommands(actionOpen);
					string file=Environment.GetEnvironmentVariable("OPMS_EDITPAT_MEASURE")??"";
					if(file!="") {
						System.IO.File.AppendAllLines(file,listCommands.Select(x => "  "+x.Replace("\r"," ").Replace("\n"," ")).Prepend("=== "+what+": "+listCommands.Count));
					}
				}
				Report("Edit Patient",() => {
					Family family=Patients.GetFamily(_familyDb.Anna.PatNum);
					using FormPatientEdit formPatientEdit=new FormPatientEdit { Patient=family.GetPatient(_familyDb.Anna.PatNum),Family=family,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
					formPatientEdit.Show();
					formPatientEdit.DialogResult=DialogResult.OK;
				});
				Report("The patient's referrals",() => WpfGalleryKit.RaiseLoad(new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum }));
				Report("Edit Referral Attachment",() => WpfGalleryKit.RaiseLoad(new FrmRefAttachEdit { RefAttachCur=refAttach.Copy() }));
				Report("Edit Referral",() => WpfGalleryKit.RaiseLoad(new FrmReferralEdit(Referrals.GetReferral(refAttach.ReferralNum))));
				Report("Edit Referral, a new one of a patient",() => WpfGalleryKit.RaiseLoad(new FrmReferralEdit(new Referral { PatNum=_familyDb.Olga.PatNum }) { IsNew=true }));
				FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
				Report("Select Referral",() => WpfGalleryKit.RaiseLoad(new FrmReferralSelect()));
				WpfGalleryKit.RaiseLoad(frmReferralSelect);
				Report("Select Referral, a letter typed",() => ((WpfControls.UI.TextBox)frmReferralSelect.FindName("textSearch")).Text+="r");
			});
		}

		#region Both ways
		///<summary>The window far off the screen, filled from the database, or from the stand-in of the API, which has the same patient.</summary>
		private sealed class EditRig:IDisposable {
			private static readonly string[] _arrayNotInPart=new[] { "BalTotal","EstBalance","HasIns","ApptModNote","FamFinUrgNote","DateTStamp" };
			private readonly long _patNum;
			public readonly PatientsKit? Kit;
			public readonly FormPatientEdit Form;
			public readonly List<JsonObject> ListSaves=new List<JsonObject>();
			///<summary>What the program said, but for its message boxes.</summary>
			public readonly List<string> ListTold=new List<string>();

			public EditRig(bool isApi,Patient patientOfPractice,Action<FamilyFacts>? actionFacts=null,Action<EditRig>? actionBeforeOpen=null,bool isNew=false) {
				ScratchDb.Connect(_dbName);
				_patNum=patientOfPractice.PatNum;
				Family family=Patients.GetFamily(_patNum);
				if(isApi) {
					FamilyFacts familyFacts=_familyDb.GetFacts(_patNum);//while the program still reads the database
					actionFacts?.Invoke(familyFacts);
					Kit=new PatientsKit();
					JsonObject jsonObject=MakeAnswer(familyFacts);
					Kit.Lists.Documents[Path]=jsonObject;
					Kit.Lists.Serve(ApiOperations.SavePatientEdit,call => {
						ListSaves.Add(call.Body);
						JsonObject jsonObjectAnswer=Kit.Lists.Documents[Path].DeepClone().AsObject();
						jsonObjectAnswer["MembersChanged"]=new JsonArray();
						return jsonObjectAnswer;
					},call => Path);
					Kit.Lists.Serve(ApiOperations.ShowPatientField,call => (string?)call.Body["Field"]=="SSN" ? new JsonObject { ["SSN"]="123456789" } : new JsonObject { ["Birthdate"]="1984-10-12" });
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				SetupListsL.ActionShowOverride=ListTold.Add;
				Form=new FormPatientEdit { Patient=family.GetPatient(_patNum),Family=family,IsNew=isNew,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				actionBeforeOpen?.Invoke(this);
				Form.Show();
				Kit?.Server.ClearRequests();
			}

			public string Path => "/patients/"+_patNum+"/Edit";
			public Panel Client => Form.PanelClient;
			public ScreenNoticePanel Notice => Client.Controls.OfType<ScreenNoticePanel>().Single();

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					System.Threading.Thread.Sleep(5);
				}
			}

			public EditRig WaitForAnswer() {
				WaitUntil(() => Client.Enabled,"the answer");
				return this;
			}

			public T Get<T>(string field) => WindowRig.Get<T>(Form,field);

			///<summary>True when the window has closed with it.</summary>
			public bool Save() {
				WindowRig.Call(Form,"butSave_Click");
				return Form.DialogResult==DialogResult.OK;
			}

			///<summary>What each field shows, by its name.</summary>
			public List<string> GetValues() {
				List<string> listValues=new List<string>();
				void Add(Control control) {
					if(control is ScreenNoticePanel) {
						return;
					}
					string text=control.Name+" ["+control.Text+"]";
					if(control is OpenPmsDental.UI.ComboBox comboBox && comboBox.SelectionModeMulti) {
						listValues.Add(text+" "+string.Join(",",comboBox.SelectedIndices)+" "+comboBox.Enabled+" "+comboBox.Visible);
						return;
					}
					foreach(string property in new[] { "Checked","SelectedIndex","ReadOnly","Enabled","Visible" }) {
						object? value=control.GetType().GetProperty(property,property=="Checked" || property=="SelectedIndex" || property=="ReadOnly" ? BindingFlags.Instance|BindingFlags.Public|BindingFlags.FlattenHierarchy : BindingFlags.Instance|BindingFlags.Public,
							null,null,Type.EmptyTypes,null)?.GetValue(control);
						text+=value==null ? "" : " "+property+"="+value;
					}
					listValues.Add(text);
					control.Controls.Cast<Control>().ToList().ForEach(Add);
				}
				Add(Client);
				return listValues;
			}

			private static JsonObject MakeAnswer(FamilyFacts familyFacts) {
				long patNum=familyFacts.PatNum;
				Patient patient=familyFacts.Members.First(x => x.PatNum==patNum);
				Family family=new Family(familyFacts.Members);
				JsonObject jsonObject=familyFacts.ToAnswer("Referrals");
				JsonObject jsonObjectPatient=((JsonArray)jsonObject["Family"]!["Members"]!).First(x => x!["PatNum"]!.GetValue<long>()==patNum)!.DeepClone().AsObject();
				foreach(string column in _arrayNotInPart) {
					jsonObjectPatient.Remove(column);
				}
				jsonObject["Patient"]=jsonObjectPatient;
				jsonObject["EmployerName"]=Employers.GetName(patient.EmployerNum);
				jsonObject["Note"]=ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),familyFacts.PatientNote);
				jsonObject["EhrPatient"]=ApiRowValues.ToJson(ApiRowTables.Get<EhrPatient>(),EhrPatients.Refresh(patNum));
				List<PatientRace> listPatientRaces=PatientRaces.GetForPatient(patNum);
				jsonObject["Races"]=new JsonArray(listPatientRaces.Select(x => (JsonNode?)x.CdcrecCode).ToArray());
				jsonObject["RaceNames"]=new JsonArray(listPatientRaces.Select(x => (JsonNode?)new JsonObject { ["CdcrecCode"]=x.CdcrecCode,["Description"]=x.Description,
					["HeirarchicalCode"]=x.HeirarchicalCode }).ToArray());
				jsonObject["Guardians"]=new JsonArray(familyFacts.Members.SelectMany(x => Guardians.Refresh(x.PatNum)).Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<Guardian>(),x)).ToArray());
				jsonObject["IsApptScheduleRestricted"]=PatRestrictions.IsRestricted(patNum,PatRestrict.ApptSchedule);
				jsonObject["SpecialtyDefNum"]=familyFacts.DictSpecialties.TryGetValue(patNum,out long defNum) ? defNum : (long?)null;
				jsonObject["CommOptOuts"]=new JsonObject { ["Text"]=new JsonArray(),["Email"]=new JsonArray() };
				OpenPmsDentalBusiness.PatientEditSameForFamily patientEditSameForFamily=new OpenPmsDentalBusiness.PatientEditSameForFamily(patient,family);
				jsonObject["SameForFamily"]=new JsonObject { ["Address"]=patientEditSameForFamily.AddressSameForFamily,["BillingAndProviders"]=patientEditSameForFamily.BillingProviderSameForFamily,
					["Notes"]=patientEditSameForFamily.AddrPhoneNotesSameForFamily,["Phones"]=patientEditSameForFamily.EmailPhoneSameForFamily,["ArriveEarly"]=patientEditSameForFamily.ArriveEarlySameForFamily,
					["AddressSuperFamily"]=patientEditSameForFamily.AddressSameForSuperFamilyVisible ? patientEditSameForFamily.AddressSameForSuperFamily : (bool?)null };
				return jsonObject;
			}

			public void Dispose() {
				if(!Form.IsDisposed) {
					Form.IsNew=false;//its cancel is a save
					Form.Close();
					Form.Dispose();
				}
				SetupListsL.ActionShowOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
			}
		}

		[TestMethod]
		[Timeout(240000)]
		public void TheWindow_ShowsTheSame_BothWays_AndAsksTheDatabaseNothing() {
			WindowRig.Run(() => {
				foreach(Patient patient in new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Clone }) {
					List<string> listDirect;
					using(EditRig editRig=new EditRig(false,patient)) {
						listDirect=editRig.GetValues();
					}
					List<string> listCommands=new List<string>();
					using(EditRig editRig=new EditRig(true,patient,actionBeforeOpen:x => QueryMonitor.Monitor=MakeMonitor(listCommands))) {
						try {
							editRig.WaitForAnswer();
						}
						finally {
							QueryMonitor.Monitor=null;
						}
						List<string> listApi=editRig.GetValues();
						Assert.IsTrue(listDirect.Count>100,listDirect.Count.ToString());
						Assert.AreEqual(string.Join("\n",listDirect.Except(listApi)),string.Join("\n",listApi.Except(listDirect)),patient.FName);
						Assert.AreEqual(listDirect.Count,listApi.Count);
						Assert.AreEqual("",string.Join("\n",listCommands),patient.FName);
					}
				}
			});
		}

		///<summary>The list under the field: the same both ways, and from memory when the window was read through the API.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACounty_IsFoundWhileTyping_BothWays_WithoutAskingTheDatabase() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				foreach(string countyName in new[] { "Samplewood","Exampleton","Sampleshire" }) {
					OpenPmsDentalBusiness.Crud.CountyCrud.Insert(new County { CountyName=countyName });
				}
				Counties.RefreshCache();
				foreach(bool isApi in new[] { false,true }) {
					using EditRig editRig=new EditRig(isApi,_familyDb.Anna).WaitForAnswer();
					List<string> Type(string typed,out List<string> listCommands) {
						editRig.Get<Control>("textCounty").Text=typed;
						listCommands=GetCommands(() => WindowRig.CallThis(editRig.Form,"textCounty_KeyUp",editRig.Form,new KeyEventArgs(Keys.E)));
						OpenPmsDental.UI.ListBox listBox=editRig.Get<OpenPmsDental.UI.ListBox>("listBoxCounties");
						return Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetTextShowingAt(x)).ToList();
					}
					Assert.AreEqual("Sampleshire,Samplewood",string.Join(",",Type("sample",out List<string> listCommandsFirst)),"API "+isApi);
					Assert.AreEqual("Samplewood",string.Join(",",Type("SampleW",out List<string> listCommandsSecond)),"API "+isApi);
					Assert.AreEqual("",string.Join(",",Type("wood",out _)),"API "+isApi);
					string commands=string.Join("\n",listCommandsFirst.Concat(listCommandsSecond));
					Assert.AreEqual(isApi,commands=="",commands);
				}
			});
		}

		private static QueryMonitor MakeMonitor(List<string> listCommands) {
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			return queryMonitor;
		}

		[TestMethod]
		[Timeout(180000)]
		public void ASave_GoesWithWhatTheWindowOpenedWith_AndSendsOnlyWhatWasChanged() {
			List<string> listMessages=WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna).WaitForAnswer();
				editRig.Get<Control>("textAddress").Text="2 Test St";
				Assert.IsTrue(editRig.Save(),string.Join(" ",editRig.ListTold));
				Assert.AreEqual("{\"Address\":\"2 Test St\"}",editRig.ListSaves.Single()["Patient"]!.ToJsonString());
				Assert.AreEqual(1,editRig.Kit!.TakeRequests().Count(x => x.Contains("/Save")));
			});
			Assert.AreEqual("",string.Join("|",listMessages));
		}

		///<summary>Somebody else saved in between: read anew, and only what both changed is refused.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASave_AfterAnotherOne_IsComparedAnew() {
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna).WaitForAnswer();
				JsonObject jsonObjectPatient=editRig.Kit!.Lists.Documents[editRig.Path]["Patient"]!.AsObject();
				jsonObjectPatient["Zip"]="98000";
				editRig.Get<Control>("textCity").Text="Newtown";
				Assert.IsTrue(editRig.Save(),string.Join(" ",editRig.ListTold));
				Assert.AreEqual("{\"City\":\"Newtown\"}",editRig.ListSaves.Single()["Patient"]!.ToJsonString());
			});
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna).WaitForAnswer();
				editRig.Kit!.Lists.Documents[editRig.Path]["Patient"]!["City"]="Othertown";
				editRig.Get<Control>("textCity").Text="Newtown";
				Assert.IsFalse(editRig.Save());
				Assert.AreEqual(0,editRig.ListSaves.Count);
				StringAssert.Contains(editRig.ListTold.Single(),"(city)");
				Assert.IsFalse(editRig.Form.IsDisposed,"It stays open with what was typed.");
			});
		}
		#endregion Both ways

		#region What the user may not see
		private static void Mask(FamilyFacts familyFacts) {
			familyFacts.IsBirthdateMasked=true;
			familyFacts.IsSsnMasked=true;
		}

		[TestMethod]
		[Timeout(180000)]
		public void Masks_AreShown_AndNeverSaved() {
			string age="";
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(false,_familyDb.Anna);
				age=editRig.Get<Control>("textAge").Text;
			});
			Assert.AreNotEqual("",age);
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna,Mask).WaitForAnswer();
				Assert.AreEqual("xxx-xx-6789",editRig.Get<Control>("textSSN").Text);
				Assert.AreEqual("xx/xx/xxxx",editRig.Get<Control>("textBirthdateMask").Text);
				Assert.IsFalse(editRig.Get<Control>("odDatePickerBirthDate").Visible);
				Assert.AreEqual(age,editRig.Get<Control>("textAge").Text,"The age is told.");
				editRig.Get<Control>("textAddress").Text="2 Test St";
				Assert.IsTrue(editRig.Save(),string.Join(" ",editRig.ListTold));
				Assert.AreEqual("{\"Address\":\"2 Test St\"}",editRig.ListSaves.Single()["Patient"]!.ToJsonString());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AValueThatWasShown_IsNoChange_AndCanBeChangedAndCleared() {
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna,Mask).WaitForAnswer();
				WindowRig.Call(editRig.Form,"butViewSSN_Click");
				WindowRig.Call(editRig.Form,"butViewBirthdate_Click");
				Assert.AreEqual("123-45-6789",editRig.Get<Control>("textSSN").Text);
				Assert.AreEqual(new DateTime(1984,10,12),editRig.Get<ODDatePicker>("odDatePickerBirthDate").GetDateTime());
				editRig.Get<Control>("textAddress").Text="2 Test St";
				Assert.IsTrue(editRig.Save(),string.Join(" ",editRig.ListTold));
				Assert.AreEqual("{\"Address\":\"2 Test St\"}",editRig.ListSaves.Single()["Patient"]!.ToJsonString());
			});
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna,Mask).WaitForAnswer();
				WindowRig.Call(editRig.Form,"butViewSSN_Click");
				WindowRig.Call(editRig.Form,"butViewBirthdate_Click");
				editRig.Get<Control>("textSSN").Text="";
				editRig.Get<ODDatePicker>("odDatePickerBirthDate").SetDateTime(DateTime.MinValue);
				Assert.IsTrue(editRig.Save(),string.Join(" ",editRig.ListTold));
				Assert.AreEqual("{\"Birthdate\":null,\"SSN\":\"\"}",editRig.ListSaves.Single()["Patient"]!.ToJsonString());
			});
		}
		#endregion What the user may not see

		#region While there is no answer
		[TestMethod]
		[Timeout(180000)]
		public void WhileLoading_NothingCanBeDone_AndItSaysSo() {
			WindowRig.Run(() => {
				using System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim(false);
				using EditRig editRig=new EditRig(true,_familyDb.Anna,actionBeforeOpen:x => x.Kit!.Server.FuncRaw=y => { manualResetEventSlim.Wait(TimeSpan.FromSeconds(30));return null; });
				Assert.IsFalse(editRig.Client.Enabled);
				Assert.IsTrue(editRig.Notice.Visible);
				Assert.AreEqual(editRig.Client.ClientSize,editRig.Notice.Size);
				editRig.WaitUntil(() => editRig.Notice.Text=="Loading...","the text");
				editRig.Form.WatchUnsavedEdits();
				manualResetEventSlim.Set();
				editRig.WaitForAnswer();
				Assert.IsFalse(editRig.Notice.Visible);
				Assert.IsFalse(editRig.Form.HasUnsavedChanges(),"What the answer fills in is no edit.");
				editRig.Get<Control>("textAddress").Text="2 Test St";
				Assert.IsTrue(editRig.Form.HasUnsavedChanges());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void WithoutAnAnswer_ItClosesAndSaysWhy() {
			foreach((int status,string text) in new[] { (404,"Selected patient has been deleted by another workstation."),(500,"This could not be read. Please try again.") }) {
				WindowRig.Run(() => {
					using EditRig editRig=new EditRig(true,_familyDb.Anna,actionBeforeOpen:x => x.Kit!.Lists.RefusalNextRead=new FakeSetupListsApi.Refusal(status,"synthetic","Synthetic"));
					editRig.WaitUntil(() => editRig.ListTold.Count>0,"the message");
					Assert.AreEqual(text,editRig.ListTold.Single());
					Assert.AreEqual(DialogResult.Cancel,editRig.Form.DialogResult);
				});
			}
		}
		#endregion While there is no answer

		#region Questions and referrals
		///<summary>The API asks them, in the save: the window does not look for others of the name, nor for the appointments.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANewPatient_WhoMightExist_IsAskedByTheSave() {
			List<string> listMessages=WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Ben,isNew:true).WaitForAnswer();
				editRig.Kit!.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"duplicate_patient","This patient might already exist.");
				Assert.IsFalse(editRig.Save(),"The question was closed.");
				Assert.AreEqual(0,editRig.ListSaves.Count);
			});
			StringAssert.Contains(string.Join("|",listMessages),"This patient might already exist.  Continue anyway?");
		}

		[TestMethod]
		[Timeout(180000)]
		public void AfterTheReferralWindows_TheAttachmentsAreAskedForAlone() {
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna).WaitForAnswer();
				StringAssert.StartsWith(editRig.Get<Control>("textReferredFrom").Text,"Referrer");
				editRig.Get<Control>("textAddress").Text="2 Test St";
				editRig.Kit!.Lists.Documents[PathReferrals(_familyDb.Anna.PatNum)]=new JsonObject { ["RefAttaches"]=new JsonArray(),["Procedures"]=new JsonArray(),["Slips"]=new JsonArray(),["PriProv"]=null,["LastVisitProvNum"]=null };
				typeof(FormPatientEdit).GetMethod("RefreshReferrals",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editRig.Form,new object?[] { null });
				editRig.WaitUntil(() => editRig.Get<Control>("textReferredFrom").Text=="","the attachments");
				Assert.AreEqual("2 Test St",editRig.Get<Control>("textAddress").Text);
				CollectionAssert.AreEqual(new[] { "GET "+PathReferrals(_familyDb.Anna.PatNum) },editRig.Kit.TakeRequests());
			});
		}
		#endregion Questions and referrals
	}
}
