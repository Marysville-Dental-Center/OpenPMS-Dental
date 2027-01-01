// READS-EDITPAT (docs/port-notes/READS-EDITPAT.md): the referral windows that Edit Patient opens, from the database and from the stand-in of the API: the same content, and no database command. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	public partial class PatientEditScreenTests {
		private static Referral _referralDoctor=null!;
		///<summary>Olga, who is a patient.</summary>
		private static Referral _referralPatient=null!;
		private static long _procNum;

		private static string PathReferrals(long patNum) => "/patients/"+patNum+"/Referrals";

		///<summary>Anna came from the doctor twice and was sent to Olga for a procedure, with a slip; Ben came from the doctor.</summary>
		private static void FillReferrals() {
			_referralDoctor=Referrals.GetFirstOrDefault(x => x.LName=="Referrer");
			_referralPatient=new Referral { PatNum=_familyDb.Olga.PatNum,LName="Fictional",FName="Olga",SSN="987654321",Telephone="5555550144" };
			_referralPatient.ReferralNum=Crud.ReferralCrud.Insert(_referralPatient);
			_procNum=Procedures.Refresh(_familyDb.Anna.PatNum)[0].ProcNum;
			void Attach(Patient patient,Referral referral,ReferralType referralType,int itemOrder,long procNum=0) {
				Crud.RefAttachCrud.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=referral.ReferralNum,RefDate=new DateTime(2026,3,itemOrder),RefType=referralType,ItemOrder=itemOrder,Note="Sample "+itemOrder,
					ProcNum=procNum });
			}
			Attach(_familyDb.Anna,_referralDoctor,ReferralType.RefFrom,2);
			Attach(_familyDb.Anna,_referralPatient,ReferralType.RefTo,3,_procNum);
			Attach(_familyDb.Ben,_referralDoctor,ReferralType.RefFrom,1);
			foreach((Referral referral,int day) in new[] { (_referralPatient,5),(_referralPatient,4),(_referralDoctor,6) }) {
				long sheetNum=Crud.SheetCrud.Insert(new Sheet { PatNum=_familyDb.Anna.PatNum,SheetType=SheetTypeEnum.ReferralSlip,DateTimeSheet=new DateTime(2026,3,day,9,0,0),FontName="Arial",FontSize=9,Description="Slip" });
				Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=sheetNum,FieldType=SheetFieldType.Parameter,FieldName="ReferralNum",FieldValue=referral.ReferralNum.ToString() });
			}
			Crud.CommlogCrud.Insert(new Commlog { ReferralNum=_referralDoctor.ReferralNum,CommDateTime=new DateTime(2026,4,2,10,0,0),Note="Sample entry",CommReferralBehavior=EnumCommReferralBehavior.TopAnchored });
			Crud.CommlogCrud.Insert(new Commlog { ReferralNum=_referralDoctor.ReferralNum,CommDateTime=new DateTime(2026,4,3,10,0,0),Note="Another entry" });
			foreach(UserGroupAttach userGroupAttach in UserGroupAttaches.GetForUser(Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum)) {//View needs it
				if(!GroupPermissions.HasPermission(userGroupAttach.UserGroupNum,EnumPermType.PatientSSNView,0)) {
					Crud.GroupPermissionCrud.Insert(new GroupPermission { UserGroupNum=userGroupAttach.UserGroupNum,PermType=EnumPermType.PatientSSNView });
				}
			}
			Cache.Refresh(InvalidType.AllLocal);
		}

		///<summary>The referral windows, which are WPF, with the stand-in that has the same as the database, or without it.</summary>
		private sealed class ReferralRig:IDisposable {
			public readonly PatientsKit? Kit;
			public readonly List<string> ListTold=new List<string>();
			public readonly List<JsonObject> ListShown=new List<JsonObject>();
			private readonly List<FrmODBase> _listFrms=new List<FrmODBase>();

			public ReferralRig(bool isApi) {
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new PatientsKit();
					Dictionary<string,JsonObject> dictDocuments=MakeDocuments();//while the program still reads the database
					foreach(KeyValuePair<string,JsonObject> keyValuePair in dictDocuments) {
						Kit.Lists.Documents[keyValuePair.Key]=keyValuePair.Value;
					}
					Kit.Lists.Serve(ApiOperations.ShowPatientField,call => {
						ListShown.Add(call.Body);
						return new JsonObject { ["SSN"]="987654321" };
					});
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				SetupListsL.ActionShowOverride=ListTold.Add;
			}

			private static JsonArray ToArray<T>(IEnumerable<T> listRows) where T : TableBase {
				return new JsonArray(listRows.Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<T>(),x)).ToArray());
			}

			private static Dictionary<string,JsonObject> MakeDocuments() {
				Dictionary<string,JsonObject> dictDocuments=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
				foreach(Referral referral in new[] { _referralDoctor,_referralPatient }) {
					dictDocuments["/referrals/"+referral.ReferralNum+"/Whole"]=new JsonObject { ["Referral"]=ApiRowValues.ToJson(ApiRowTables.Get<Referral>(),Referrals.GetReferral(referral.ReferralNum)),
						["ClinicNums"]=new JsonArray(),["Commlogs"]=ToArray(Commlogs.GetForReferral(referral.ReferralNum)),["Covers"]=new JsonObject() };
				}
				foreach(Patient patient in new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Olga }) {
					List<RefAttach> listRefAttaches=RefAttaches.RefreshFiltered(patient.PatNum,true,0);
					dictDocuments[PathReferrals(patient.PatNum)]=new JsonObject {
						["RefAttaches"]=ToArray(listRefAttaches),
						["Procedures"]=new JsonArray(listRefAttaches.Where(x => x.ProcNum>0).Select(x => Procedures.GetOneProc(x.ProcNum,false)).Select(x => (JsonNode?)new JsonObject { ["ProcNum"]=x.ProcNum,["CodeNum"]=x.CodeNum,
							["Surf"]=x.Surf,["ToothNum"]=x.ToothNum,["ToothRange"]=x.ToothRange,["UnitQty"]=x.UnitQty,["UnitQtyType"]="MultProcs" }).ToArray()),
						["Slips"]=new JsonArray(new[] { _referralDoctor,_referralPatient }.SelectMany(x => Sheets.GetReferralSlips(patient.PatNum,x.ReferralNum).Select(y => (JsonNode?)new JsonObject { ["SheetNum"]=y.SheetNum,
							["ReferralNum"]=x.ReferralNum,["DateTimeSheet"]=new DateTimeOffset(y.DateTimeSheet).ToString("yyyy-MM-ddTHH:mm:sszzz") })).ToArray()),
						["PriProv"]=patient.PriProv,["LastVisitProvNum"]=null,
					};
				}
				dictDocuments["/patients/"+_familyDb.Olga.PatNum]=PatientsKit.ToJson(Patients.GetPat(_familyDb.Olga.PatNum));
				return dictDocuments;
			}

			///<summary>Who uses a source, as the database has it.</summary>
			public void ServeUses(Referral referral) {
				if(Kit==null) {
					return;
				}
				ApiRouting.FuncIsReadRoutedOverride=null;
				JsonObject Make(string use,ReferralType referralType) {
					List<(string name,int times)> listNames=RefAttaches.GetPats(referral.ReferralNum,referralType).GroupBy(x => x).Select(x => (x.Key,x.Count())).ToList();
					return new JsonObject { ["Use"]=use,["Count"]=listNames.Count,["HasMore"]=false,["Items"]=new JsonArray(listNames.Select((x,i) => (JsonNode?)new JsonObject { ["PatNum"]=i+1,
						["LName"]=x.name.Split(", ")[0],["FName"]=x.name.Split(", ")[1],["MiddleI"]="",["Preferred"]="",["Times"]=x.times }).ToArray()) };
				}
				Kit.Lists.Documents["/patients/RecordUses"]=new JsonObject { ["Uses"]=new JsonArray(Make("ReferredTo",ReferralType.RefTo),Make("ReferredFrom",ReferralType.RefFrom)) };
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			}

			public T Open<T>(T frm) where T : FrmODBase {
				Raise(frm);
				WaitUntil(() => Content(frm).IsEnabled,"the answer");
				return frm;
			}

			public void Raise(FrmODBase frm) {
				_listFrms.Add(frm);
				WpfGalleryKit.RaiseLoad(frm);
			}

			public static FrameworkElement Content(FrmODBase frm) => (FrameworkElement)frm.Content;

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					System.Windows.Forms.Application.DoEvents();
					System.Threading.Thread.Sleep(5);
				}
			}

			public void Dispose() {
				SetupListsL.ActionShowOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
			}
		}

		///<summary>What each control of a window shows, by its name.</summary>
		private static List<string> GetShown(FrmODBase frm) {
			List<string> listValues=new List<string> { frm.Text };
			foreach(FieldInfo fieldInfo in frm.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly)) {
				if(!(fieldInfo.GetValue(frm) is FrameworkElement element) || element.Name=="") {
					continue;
				}
				string text=element.Name+" "+element.Visibility+" "+element.IsEnabled;
				foreach(string property in new[] { "Text","Checked","SelectedIndex","ReadOnly" }) {
					text+=" ["+element.GetType().GetProperties().FirstOrDefault(x => x.Name==property && x.GetIndexParameters().Length==0)?.GetValue(element)+"]";
				}
				if(element is WpfControls.UI.ComboBox comboBox) {
					text+=" "+string.Join("|",Enumerable.Range(0,comboBox.Items.Count).Select(x => comboBox.Items.GetTextShowingAt(x)));
				}
				if(element is WpfControls.UI.ListBox listBox) {
					text+=" "+string.Join("|",Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetTextShowingAt(x)));
				}
				if(element is WpfControls.UI.Grid grid) {
					text+=" "+grid.Title+" "+grid.GetSelectedIndex()+" "+string.Join("|",grid.ListGridRows.Select(x => string.Join(";",x.Cells.Select(y => y.Text))));
				}
				listValues.Add(text);
			}
			return listValues;
		}

		private static void AssertSameBothWays(string what,Func<FrmODBase> funcMake,Referral? referralUses=null) {
			WindowRig.Run(() => {
				List<string> listDirect;
				using(ReferralRig referralRig=new ReferralRig(false)) {
					listDirect=GetShown(referralRig.Open(funcMake()));
				}
				using(ReferralRig referralRig=new ReferralRig(true)) {
					if(referralUses!=null) {
						referralRig.ServeUses(referralUses);
					}
					FrmODBase frm=null!;
					List<string> listCommands=GetCommands(() => frm=referralRig.Open(funcMake()));
					List<string> listApi=GetShown(frm);
					Assert.IsTrue(listDirect.Count>5,what);
					Assert.AreEqual(string.Join("\n",listDirect),string.Join("\n",listApi),what);
					Assert.AreEqual("",string.Join("\n",listCommands),what);
					Assert.AreEqual("",string.Join("\n",referralRig.ListTold),what);
				}
			});
		}

		[TestMethod]
		[Timeout(240000)]
		public void TheReferralWindows_ShowTheSame_BothWays_AndAskTheDatabaseNothing() {
			AssertSameBothWays("The patient's referrals",() => new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum });
			AssertSameBothWays("Those of a procedure",() => new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum,ProcNum=_procNum });
			foreach(RefAttach refAttach in RefAttaches.RefreshFiltered(_familyDb.Anna.PatNum,true,0)) {
				AssertSameBothWays("Attachment "+refAttach.ItemOrder,() => new FrmRefAttachEdit { RefAttachCur=refAttach.Copy() });
			}
			AssertSameBothWays("The doctor",() => new FrmReferralEdit(_referralDoctor.Copy()),_referralDoctor);
			AssertSameBothWays("The patient who is a source",() => new FrmReferralEdit(_referralPatient.Copy()),_referralPatient);
			AssertSameBothWays("A new one of a patient",() => new FrmReferralEdit(new Referral { PatNum=_familyDb.Olga.PatNum }) { IsNew=true });
			AssertSameBothWays("A new one",() => new FrmReferralEdit(new Referral()) { IsNew=true });
			AssertSameBothWays("Select Referral",() => new FrmReferralSelect());
		}

		///<summary>The names, the procedure and the slips are really in what the comparison above looks at.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheReferralWindows_ShowWhatThePracticeHas() {
			WindowRig.Run(() => {
				using ReferralRig referralRig=new ReferralRig(true);
				referralRig.ServeUses(_referralDoctor);
				string text=string.Join("\n",GetShown(referralRig.Open(new FrmReferralEdit(_referralDoctor.Copy()))));
				StringAssert.Contains(text,"Sampleton, Anna (2)");
				StringAssert.Contains(text,"Sampleton, Ben");
				StringAssert.Contains(text,"Another entry");
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)referralRig.Open(new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum }).FindName("gridMain");
				Assert.AreEqual(3,grid.ListGridRows.Count);
				RefAttach refAttach=RefAttaches.RefreshFiltered(_familyDb.Anna.PatNum,true,0).Single(x => x.ProcNum>0);
				FrmRefAttachEdit frmRefAttachEdit=referralRig.Open(new FrmRefAttachEdit { RefAttachCur=refAttach });
				Assert.AreNotEqual("",((WpfControls.UI.TextBox)frmRefAttachEdit.FindName("textProc")).Text);
				Assert.AreEqual(2,((WpfControls.UI.ListBox)frmRefAttachEdit.FindName("listSheets")).Items.Count);
			});
		}

		///<summary>The list can show fewer rows than the patient has: the row that is selected is the one that counts, not its place among all.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheReferralsOfAProcedure_SelectTheRowThatIsShown() {
			foreach(bool isApi in new[] { false,true }) {
				WindowRig.Run(() => {
					using ReferralRig referralRig=new ReferralRig(isApi);
					RefAttach refAttach=RefAttaches.RefreshFiltered(_familyDb.Anna.PatNum,true,0).Single(x => x.ProcNum>0);
					FrmReferralsPatient frmReferralsPatient=referralRig.Open(new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum,ProcNum=_procNum,IsSelectionMode=true });
					WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmReferralsPatient.FindName("gridMain");
					Assert.AreEqual(1,grid.ListGridRows.Count);
					typeof(FrmReferralsPatient).GetMethod("RefreshGrid",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmReferralsPatient,new object[] { refAttach.RefAttachNum });
					ReferralRig.WaitUntil(() => grid.GetSelectedIndex()==0,"the selection");
					WindowRig.Call(frmReferralsPatient,"butOK_Click");
					Assert.AreEqual(refAttach.RefAttachNum,frmReferralsPatient.RefAttachNum);
				});
			}
		}

		///<summary>After Change Referral the slips are those of the referral that is shown.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAttachmentsSlips_AreOfTheReferralThatIsShown() {
			foreach(bool isApi in new[] { false,true }) {
				WindowRig.Run(() => {
					using ReferralRig referralRig=new ReferralRig(isApi);
					FrmRefAttachEdit frmRefAttachEdit=referralRig.Open(new FrmRefAttachEdit { RefAttachCur=RefAttaches.RefreshFiltered(_familyDb.Anna.PatNum,true,0).Single(x => x.ProcNum>0) });
					WpfControls.UI.ListBox listBox=(WpfControls.UI.ListBox)frmRefAttachEdit.FindName("listSheets");
					Assert.AreEqual(2,listBox.Items.Count);
					((WpfControls.UI.TextBox)frmRefAttachEdit.FindName("textNote")).Text="Typed before";
					WindowRig.CallThis(frmRefAttachEdit,"ShowReferral",_referralDoctor.ReferralNum);
					Assert.AreEqual(1,listBox.Items.Count);
					Assert.AreEqual("Typed before",((WpfControls.UI.TextBox)frmRefAttachEdit.FindName("textNote")).Text,"It went back to what was saved.");
				});
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void ASourcesNumber_IsMasked_ShownWhenAsked_AndNotSaved() {
			WindowRig.Run(() => {
				using ReferralRig referralRig=new ReferralRig(true);
				referralRig.ServeUses(_referralPatient);
				string path="/referrals/"+_referralPatient.ReferralNum;
				referralRig.Kit!.Lists.Documents[path+"/Whole"]["Referral"]!["SSN"]="xxxxx4321";//as the API gives it
				referralRig.Kit.Lists.Documents[path]=referralRig.Kit.Lists.Documents[path+"/Whole"]["Referral"]!.DeepClone().AsObject();
				List<JsonObject> listSaves=new List<JsonObject>();
				referralRig.Kit.Lists.Serve(ApiOperations.UpdateReferral,call => {
					listSaves.Add(call.Body);
					return referralRig.Kit.Lists.Documents[path].DeepClone();
				},call => path);
				FrmReferralEdit frmReferralEdit=referralRig.Open(new FrmReferralEdit(_referralPatient.Copy()));
				WpfControls.UI.TextBox textBox=(WpfControls.UI.TextBox)frmReferralEdit.FindName("textSSN");
				Assert.AreEqual("xxx-xx-4321",textBox.Text);
				WindowRig.Call(frmReferralEdit,"butViewSSN_Click");
				Assert.AreEqual("987654321",textBox.Text);
				Assert.AreEqual(_referralPatient.ReferralNum,(long)referralRig.ListShown.Single()["ReferralNum"]!);
				Assert.AreEqual("ReferralEdit",(string?)referralRig.ListShown.Single()["Place"]);
				((WpfControls.UI.TextRich)frmReferralEdit.FindName("textNotes")).Text="A new note";
				WindowRig.Call(frmReferralEdit,"butSave_Click");
				Assert.AreEqual("",string.Join("\n",referralRig.ListTold));
				Assert.AreEqual("{\"Note\":\"A new note\"}",listSaves.Single().ToJsonString());
			});
		}

		///<summary>An answer without the number: the window opens, says that it isn't shown, and a save of something else neither sends nor empties it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASourceWhoseNumberIsNotTold_IsShown_AndKeepsIt() {
			foreach(Referral referral in new[] { _referralDoctor,_referralPatient }) {
				WindowRig.Run(() => {
					using ReferralRig referralRig=new ReferralRig(true);
					referralRig.ServeUses(referral);
					string path="/referrals/"+referral.ReferralNum;
					referralRig.Kit!.Lists.Documents[path+"/Whole"]["Referral"]!.AsObject().Remove("SSN");
					referralRig.Kit.Lists.Documents[path]=referralRig.Kit.Lists.Documents[path+"/Whole"]["Referral"]!.DeepClone().AsObject();
					List<JsonObject> listSaves=new List<JsonObject>();
					referralRig.Kit.Lists.Serve(ApiOperations.UpdateReferral,call => {
						listSaves.Add(call.Body);
						return referralRig.Kit.Lists.Documents[path].DeepClone();
					},call => path);
					FrmReferralEdit frmReferralEdit=referralRig.Open(new FrmReferralEdit(referral.Copy()));
					WpfControls.UI.TextBox textBox=(WpfControls.UI.TextBox)frmReferralEdit.FindName("textSSN");
					Assert.AreEqual("(not shown)",textBox.Text);
					Assert.IsTrue(textBox.ReadOnly);
					Assert.IsFalse(((WpfControls.UI.Button)frmReferralEdit.FindName("butViewSSN")).Visible);
					((WpfControls.UI.TextRich)frmReferralEdit.FindName("textNotes")).Text="A new note";
					WindowRig.Call(frmReferralEdit,"butSave_Click");
					Assert.AreEqual("",string.Join("\n",referralRig.ListTold));
					Assert.AreEqual("{\"Note\":\"A new note\"}",listSaves.Single().ToJsonString());
				});
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void ANewSourceMadeOfAPatient_WhoseNumberIsMasked_TakesItFromThePatient() {
			WindowRig.Run(() => {
				using ReferralRig referralRig=new ReferralRig(true);
				JsonObject jsonPatient=PatientsKit.ToJson(Patients.GetPat(_familyDb.Ben.PatNum));//Olga is a source already: the window would ask about the name
				jsonPatient["SSN"]="xxxxx6789";
				referralRig.Kit!.Lists.Documents["/patients/"+_familyDb.Ben.PatNum]=jsonPatient;
				List<JsonObject> listBodies=referralRig.Kit.Serve(ApiOperations.CreateReferral,ApiRowValues.ToJson(ApiRowTables.Get<Referral>(),_referralPatient));
				FrmReferralEdit frmReferralEdit=referralRig.Open(new FrmReferralEdit(new Referral { PatNum=_familyDb.Ben.PatNum }) { IsNew=true });
				Assert.AreEqual("xxx-xx-6789",((WpfControls.UI.TextBox)frmReferralEdit.FindName("textSSN")).Text);
				WindowRig.Call(frmReferralEdit,"butSave_Click");
				Assert.AreEqual("",string.Join("\n",referralRig.ListTold));
				JsonObject jsonObject=listBodies.Single();
				Assert.IsTrue((bool)jsonObject["SSNFromPatient"]!);
				Assert.IsFalse(jsonObject.ContainsKey("SSN"),jsonObject.ToJsonString());
				Assert.AreEqual(_familyDb.Ben.PatNum,(long)jsonObject["PatNum"]!);
			});
		}

		///<summary>The API did it, but its answer never came: whoever adds the same referral again sends the first one again, with its key. A new one made a second attachment.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AReferralAddedAgain_AfterALostAnswer_IsThereOnce() {
			WindowRig.Run(() => {
				using ReferralRig referralRig=new ReferralRig(true);
				FrmReferralsPatient frmReferralsPatient=referralRig.Open(new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum });
				List<JsonObject> listBodies=new List<JsonObject>();
				referralRig.Kit!.Lists.Serve(ApiOperations.CreateRefAttach,call => {
					listBodies.Add(call.Body);
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<RefAttach>(),MakeAttach());
					jsonObject["RefAttachNum"]=900+listBodies.Count;
					return jsonObject;
				});
				RefAttach MakeAttach(ReferralType referralType=ReferralType.RefFrom) {
					return new RefAttach { PatNum=_familyDb.Anna.PatNum,ReferralNum=_referralDoctor.ReferralNum,RefType=referralType,RefDate=new DateTime(2026,3,9),ItemOrder=7,Note="" };
				}
				RefAttach? Save(RefAttach refAttach) {
					return (RefAttach?)typeof(FrmReferralsPatient).GetMethod("SaveNew",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmReferralsPatient,new object[] { refAttach });
				}
				referralRig.Kit.Lists.CountAnswersToLose=10;//the transport's own tries too
				Assert.IsNull(Save(MakeAttach()));
				Assert.AreEqual(1,referralRig.ListTold.Count);
				referralRig.Kit.Lists.CountAnswersToLose=0;
				Assert.AreEqual(901,Save(MakeAttach())!.RefAttachNum);
				Assert.AreEqual(1,listBodies.Count,"One attachment.");
				Assert.AreEqual(902,Save(MakeAttach())!.RefAttachNum,"Added once more after it was saved: a second one, as it was meant.");
				referralRig.Kit.Lists.CountAnswersToLose=10;
				Assert.IsNull(Save(MakeAttach()));
				referralRig.Kit.Lists.CountAnswersToLose=0;
				Assert.AreEqual(904,Save(MakeAttach(ReferralType.RefTo))!.RefAttachNum,"Another one is one of its own.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AReferralWindow_WithoutAnAnswer_ClosesAndSaysWhy() {
			foreach((int status,string text) in new[] { (404,"This referral has been deleted by another workstation."),(500,"This could not be read. Please try again.") }) {
				WindowRig.Run(() => {
					using ReferralRig referralRig=new ReferralRig(true);
					string path="/referrals/"+_referralDoctor.ReferralNum+"/Whole";
					referralRig.ServeUses(_referralDoctor);
					if(status==404) {
						referralRig.Kit!.Lists.Documents.Remove(path);
					}
					else {
						referralRig.Kit!.Lists.Documents[path].Remove("ClinicNums");//an answer that cannot be read
					}
					bool isClosed=false;
					FrmReferralEdit frmReferralEdit=new FrmReferralEdit(_referralDoctor.Copy());
					frmReferralEdit.FormClosed+=(sender,e) => isClosed=true;
					frmReferralEdit.Show();
					ReferralRig.WaitUntil(() => isClosed,"the window closes");
					Assert.AreEqual(text,referralRig.ListTold.Single());
				});
			}
		}

		///<summary>While the answer is on its way a window is empty, takes neither click nor key, and says that it loads. With the variable OPMS_EDITPAT_GALLERY (a folder), pictures of it and of the filled window, 100% and 150%.
		///</summary>
		[TestMethod]
		[Timeout(240000)]
		public void AReferralWindow_WhileLoading_SaysSo_AndTakesNothing() {
			string folder=Environment.GetEnvironmentVariable("OPMS_EDITPAT_GALLERY")??"";
			void Draw(FrmODBase frm,string name) {
				WpfGalleryKit.LayOut(frm);
				if(folder=="" || !WpfGalleryKit.RendersWpf()) {
					return;
				}
				System.IO.Directory.CreateDirectory(folder);
				WpfGalleryKit.Render(frm,System.IO.Path.Combine(folder,name+"-100.png"),1);
				WpfGalleryKit.Render(frm,System.IO.Path.Combine(folder,name+"-150.png"),1.5f);
			}
			WindowRig.Run(() => {
				using ReferralRig referralRig=new ReferralRig(true);
				referralRig.ServeUses(_referralDoctor);
				RefAttach refAttach=RefAttaches.RefreshFiltered(_familyDb.Anna.PatNum,true,0).Single(x => x.ProcNum>0);//before the stand-in holds its answers back: this read waits for one
				foreach((string name,Func<FrmODBase> funcMake) in new (string,Func<FrmODBase>)[] { ("edit-referral",() => new FrmReferralEdit(_referralDoctor.Copy())),
					("patients-referrals",() => new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum }),
					("attachment",() => new FrmRefAttachEdit { RefAttachCur=refAttach }) })
				{
					using System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim(false);
					referralRig.Kit!.Server.FuncRaw=x => { manualResetEventSlim.Wait(TimeSpan.FromSeconds(30));return null; };
					FrmODBase frm=funcMake();
					referralRig.Raise(frm);
					System.Windows.Controls.Grid grid=(System.Windows.Controls.Grid)frm.Content;
					Assert.IsFalse(grid.IsEnabled,name);
					bool IsSaid() => grid.Children.OfType<System.Windows.Controls.Border>().Any(x => x.Visibility==Visibility.Visible && (x.Child as System.Windows.Controls.TextBlock)?.Text=="Loading...");
					ReferralRig.WaitUntil(IsSaid,"the text of "+name);
					Draw(frm,name+"-loading");
					manualResetEventSlim.Set();
					ReferralRig.WaitUntil(() => grid.IsEnabled && !IsSaid(),"the answer of "+name);
					Draw(frm,name);
				}
			});
		}

		#region The chart number and who has it
		[TestMethod]
		[Timeout(180000)]
		public void TheNextChartNumber_ComesFromTheApi() {
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna).WaitForAnswer();
				editRig.Kit!.Lists.Documents["/patients/NextChartNumber"]=new JsonObject { ["ChartNumber"]="1042" };
				WindowRig.Call(editRig.Form,"butAuto_Click");
				editRig.WaitUntil(() => editRig.Get<System.Windows.Forms.Control>("textChartNumber").Text=="1042","the number");
				editRig.Kit.Lists.RefusalNextRead=new FakeSetupListsApi.Refusal(409,"chart_number_too_large","The highest is too large.");
				WindowRig.Call(editRig.Form,"butAuto_Click");
				editRig.WaitUntil(() => editRig.ListTold.Count>0,"the refusal");
				Assert.AreEqual("1042",editRig.Get<System.Windows.Forms.Control>("textChartNumber").Text);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AChartNumberThatIsTaken_SaysByWhom() {
			WindowRig.Run(() => {
				using EditRig editRig=new EditRig(true,_familyDb.Anna).WaitForAnswer();
				editRig.Get<System.Windows.Forms.Control>("textChartNumber").Text="77";
				editRig.Kit!.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"chart_number_taken","This chart number is taken.",x => x["references"]=new JsonArray(new JsonObject {
					["kind"]="Patient",["num"]=_familyDb.Dora.PatNum,["text"]="patient "+_familyDb.Dora.PatNum,["name"]="Dora Example" }));
				Assert.IsFalse(editRig.Save());
				Assert.AreEqual("This chart number is already in use by: Dora Example",editRig.ListTold.Single());
				Assert.IsFalse(string.Join("\n",editRig.Kit.ListLog).Contains("Dora"),"A name is never logged.");
			});
		}
		#endregion The chart number and who has it
	}
}
