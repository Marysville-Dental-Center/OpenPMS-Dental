// READS-INS, piece 2 (docs/port-notes/READS-INS.md): the real Edit Insurance Plan window (loaded, never shown) with insurance setup read and saved through the stand-in API. The plan, the subscription and
// the coverage are not in the scratch database, so whatever the window still asked there would be missing from it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalTests;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace M2INSPLANTests {
	[TestClass]
	public class InsPlanReadWindowDbTests {
		private const BindingFlags INSTANCE=BindingFlags.Instance|BindingFlags.NonPublic;
		private const long PLAN=9000005;
		private const string EDIT="/insplans/9000005/Edit";
		private const string ASKED="GET "+EDIT+"?PatPlanNum=9000009";
		private long _carrierNum;

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
			Carrier carrier=new Carrier { CarrierName="Window Dental Read",Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",CDAnetVersion="",TIN="" };
			_carrierNum=Carriers.Insert(carrier);
			Carriers.RefreshCache();
		}

		#region The stand-in
		private static JsonObject MakeName(long patNum,string lName) => new JsonObject { ["PatNum"]=patNum,["LName"]=lName,["FName"]="Sam",["Preferred"]="",["MiddleI"]="" };

		private static InsPlan MakePlan(long carrierNum) => new InsPlan { PlanNum=PLAN,CarrierNum=carrierNum,GroupName="Example Works",GroupNum="100",PlanType="",FilingCode=0,ShowBaseUnits=false,
			ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm) };//without one the window chooses the default claim form, which is a change

		private static JsonObject MakeEdit(long carrierNum) {
			Benefit benefit=InsuranceKit.Filled(new Benefit { BenefitNum=9000020,PlanNum=PLAN,BenefitType=InsBenefitType.Limitations,CoverageLevel=BenefitCoverageLevel.Individual,Percent=-1,
				MonetaryAmt=1000,TimePeriod=BenefitTimePeriod.CalendarYear });
			return new JsonObject { ["Plan"]=InsuranceKit.ToJson(MakePlan(carrierNum)),
				["InsSub"]=InsuranceKit.ToJson(new InsSub { InsSubNum=9000007,PlanNum=PLAN,Subscriber=9000010,SubscriberID="STORED" }),
				["PatPlan"]=InsuranceKit.ToJson(new PatPlan { PatPlanNum=9000009,PatNum=9000011,Ordinal=1,InsSubNum=9000007 }),
				["Benefits"]=InsPlanEditCalls.ToJson(new[] { benefit }),["SubstitutionLinks"]=new JsonArray(),["Carrier"]=null,["EmployerName"]="",
				["Subscriber"]=MakeName(9000010,"Sampleton"),["Patient"]=MakeName(9000011,"Example"),["SubscriberFamily"]=new JsonArray(),
				["Adjustments"]=new JsonArray(new JsonObject { ["ClaimProcNum"]=9000070,["PlanNum"]=PLAN,["ProcDate"]="2026-03-02",["InsPayAmt"]=12.5,["DedApplied"]=3,["ETag"]="\"c1\"" }),
				["OtherSubscriptionCount"]=501,
				["OtherSubscribers"]=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["InsSubNum"]=9000030,["PatNum"]=9000040,["LName"]="Other",["FName"]="Sam" }),["Count"]=501,["HasMore"]=true },
				["DateLastBenefitRequest"]="2026-04-05",["DateBenefitsVerified"]="2026-05-06",["DateEligibilityVerified"]="2026-05-07",
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(9000010,9000011) },["ServerDateTime"]="2026-09-01T09:00:00-07:00" };
		}

		///<summary>With insurance setup read and saved through the stand-in, and the window loaded over it on a thread of its own, as the program shows it.</summary>
		private void RunWindow(Action<InsuranceKit> actionBefore,Action<InsuranceKit,FormInsPlan,List<string>> action,bool isNewPlan=false) {
			ApiTestKit.MakeCertificates();
			List<string> listShown=new List<string>();
			Exception? exception=null;
			try {
				using InsuranceKit kit=new InsuranceKit();
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
				InsuranceKit.ShowTo(listShown.Add);
				kit.Lists.Documents[EDIT]=MakeEdit(_carrierNum);
				actionBefore(kit);
				Thread thread=new Thread(() => {
					try {
						Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
						//The rows of the caller are older than what is stored.
						using FormInsPlan formInsPlan=new FormInsPlan(InsuranceKit.Filled(new InsPlan { PlanNum=PLAN,GroupName="Older" }),
							InsuranceKit.Filled(new PatPlan { PatPlanNum=9000009,PatNum=9000011,InsSubNum=9000007 }),InsuranceKit.Filled(new InsSub { InsSubNum=9000007,PlanNum=PLAN,SubscriberID="OLDER" })) { IsNewPlan=isNewPlan };
						typeof(Form).GetMethod("OnLoad",INSTANCE)!.Invoke(formInsPlan,new object[] { EventArgs.Empty });
						action(kit,formInsPlan,listShown);
					}
					catch(Exception ex) {
						exception=ex;
					}
				});
				thread.SetApartmentState(ApartmentState.STA);
				thread.Start();
				thread.Join();
			}
			finally {
				InsuranceKit.ShowTo(null);
				ApiRouting.FuncIsReadRoutedOverride=null;
				ApiTestKit.AssemblyCleanup();
				UserGroupAttaches.RefreshCache();//the kit has filled them
				GroupPermissions.RefreshCache();
			}
			if(exception!=null) {
				throw new Exception("The window failed: "+exception.GetBaseException().Message,exception);
			}
		}

		private static T Get<T>(FormInsPlan formInsPlan,string name) => (T)typeof(FormInsPlan).GetField(name,INSTANCE)!.GetValue(formInsPlan)!;

		private static string GetText(FormInsPlan formInsPlan,string name) => Get<Control>(formInsPlan,name).Text;
		#endregion The stand-in

		[TestMethod]
		public void Opening_AsksOnce_AndShowsWhatIsStored() {
			RunWindow(kit => { },(kit,formInsPlan,listShown) => {
				kit.AssertRequests(ASKED);
				Assert.AreEqual("",string.Join("/",listShown));
				Assert.AreEqual("Example Works|100|Window Dental Read|STORED|Sampleton, Sam|501|4/5/2026|5/6/2026|5/7/2026",string.Join("|",new[] { "textGroupName","textGroupNum","textCarrier","textSubscriberID",
					"textSubscriber","textLinkedNum","textElectBenLastDate","textDateLastVerifiedBenefits","textDateLastVerifiedPatPlan" }.Select(x => GetText(formInsPlan,x))));
				Assert.AreEqual(1000,Get<List<Benefit>>(formInsPlan,"_listBenefits").Single().MonetaryAmt);
				Assert.AreEqual(9000070L,Get<System.Collections.ArrayList>(formInsPlan,"_arrayListAdj").Cast<ClaimProc>().Single().ClaimProcNum);
			});
		}

		[TestMethod]
		public void Save_LooksOnceHowItIsNow_AndSendsWhatWasChanged() {
			RunWindow(kit => kit.Lists.Serve(ApiOperations.SaveInsPlanEdit,call => {
				JsonObject jsonObject=MakeEdit(_carrierNum);
				jsonObject["InsSub"]!["SubscriberID"]="TYPED";
				return new JsonObject { ["Edit"]=jsonObject,["Warnings"]=new JsonArray() };
			},call => EDIT),(kit,formInsPlan,listShown) => {
				kit.TakeRequests();
				Get<Control>(formInsPlan,"textSubscriberID").Text="TYPED";
				typeof(FormInsPlan).GetMethod("butSave_Click",INSTANCE)!.Invoke(formInsPlan,new object[] { formInsPlan,EventArgs.Empty });
				Assert.AreEqual("",string.Join("/",listShown));
				Assert.AreEqual(DialogResult.OK,formInsPlan.DialogResult);
				JsonObject body=JsonNode.Parse(kit.GetBody())!.AsObject();
				Assert.AreEqual("{\"SubscriberID\":\"TYPED\"}",body["InsSub"]!.ToJsonString());
				Assert.AreEqual("",body["Plan"]?.ToJsonString()??"","Nothing of the plan was changed.");
				kit.AssertRequests(ASKED,ASKED,"POST /insplans/Save");
			});
		}

		#region Save again after no answer
		private static void PressSave(FormInsPlan formInsPlan) {
			typeof(FormInsPlan).GetMethod("butSave_Click",INSTANCE)!.Invoke(formInsPlan,new object[] { formInsPlan,EventArgs.Empty });
		}

		///<summary>The save stores the group number typed, and carrierNum: the plan has another time of its last change then, as every save gives it.</summary>
		private void ServeSave(InsuranceKit kit,long carrierNum) {
			kit.Lists.Serve(ApiOperations.SaveInsPlanEdit,call => {
				JsonObject jsonObject=MakeEdit(carrierNum);
				InsPlan insPlan=MakePlan(carrierNum);
				insPlan.GroupNum=(string?)call.Body["Plan"]?["GroupNum"]??"100";
				insPlan.SecDateTEdit=new DateTime(2026,9,1,9,5,0);
				jsonObject["Plan"]=InsuranceKit.ToJson(insPlan);
				kit.Lists.Documents[EDIT]=jsonObject;
				return new JsonObject { ["Edit"]=jsonObject.DeepClone(),["Warnings"]=new JsonArray() };
			},call => EDIT);
		}

		private static List<string> GetKeys(InsuranceKit kit) => kit.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")).ToList();

		private static string GetGroupNumStored(InsuranceKit kit) => (string)kit.Lists.Documents[EDIT]["Plan"]!["GroupNum"]!;

		///<summary>The API did it, but its answer never came: the second press sends the same with the same key, asks nothing of the plan, which looks changed by somebody else, and closes the window.</summary>
		[TestMethod]
		public void SaveAgain_AfterALostAnswer_ClosesAsSaved() {
			RunWindow(kit => ServeSave(kit,_carrierNum),(kit,formInsPlan,listShown) => {
				Get<Control>(formInsPlan,"textGroupNum").Text="200";
				kit.Lists.CountAnswersToLose=10;//the transport's own tries too
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.None,1,"200"),(formInsPlan.DialogResult,listShown.Count,GetGroupNumStored(kit)));
				StringAssert.Contains(listShown[0],"Press Save again","Staff know what to do.");
				string key=GetKeys(kit).Distinct().Single();
				string body=kit.GetBody();
				kit.Lists.CountAnswersToLose=0;
				kit.TakeRequests();
				PressSave(formInsPlan);
				Assert.AreEqual(DialogResult.OK,formInsPlan.DialogResult,string.Join("/",listShown));
				Assert.AreEqual((key,body,1),(GetKeys(kit).Single(),kit.GetBody(),listShown.Count));
				kit.AssertRequests("POST /insplans/Save");
			});
		}

		///<summary>A plan that is changed for everybody on it can take minutes. The window's thread was held for them, and gave up after 30 seconds. The progress window stands meanwhile, and a question of the API comes on
		///the window's thread.</summary>
		[TestMethod]
		public void Save_ForAllSubscribers_WaitsBesideTheWindow() {
			int threadIdAsked=0;
			InsuranceL.FuncAskOverride=text => {
				threadIdAsked=Environment.CurrentManagedThreadId;
				return true;
			};
			try {
				RunWindow(kit => kit.Lists.Serve(ApiOperations.SaveInsPlanEdit,call => {
					Thread.Sleep(1500);
					return new JsonObject { ["Edit"]=MakeEdit(_carrierNum),["Warnings"]=new JsonArray() };
				},call => EDIT),(kit,formInsPlan,listShown) => {
					bool isProgressShown=false;
					using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=20 };
					timer.Tick+=(sender,e) => isProgressShown|=Application.OpenForms.Cast<Form>().Any(x => x.Visible && x.Text=="Progress");
					timer.Start();
					Get<RadioButton>(formInsPlan,"radioChangeAll").Checked=true;
					Get<Control>(formInsPlan,"textGroupNum").Text="200";
					kit.Lists.RefusalNext=InsuranceKit.Question("blue_book_deleted","The rows of the Blue Book are deleted. Continue?");
					PressSave(formInsPlan);
					Assert.AreEqual(DialogResult.OK,formInsPlan.DialogResult,string.Join("/",listShown));
					Assert.IsTrue(isProgressShown,"The window's thread goes on.");
					Assert.AreEqual(Environment.CurrentManagedThreadId,threadIdAsked);
					JsonObject body=JsonNode.Parse(kit.GetBody())!.AsObject();
					Assert.IsTrue((bool)body["ForAll"]!);
					Assert.AreEqual("Yes",(string?)body["Answers"]!["blue_book_deleted"]);
				});
			}
			finally {
				InsuranceL.FuncAskOverride=null;
			}
		}

		///<summary>What was changed after the first Save is not in it: that one stands, and it is said.</summary>
		[TestMethod]
		public void SaveAgain_WithAChangeSince_FinishesTheFirst_AndSaysSo() {
			RunWindow(kit => ServeSave(kit,_carrierNum),(kit,formInsPlan,listShown) => {
				Get<Control>(formInsPlan,"textGroupNum").Text="200";
				kit.Lists.CountAnswersToLose=10;
				PressSave(formInsPlan);
				Get<Control>(formInsPlan,"textGroupNum").Text="300";
				PressSave(formInsPlan);//no answer once more
				Assert.AreEqual((DialogResult.None,2),(formInsPlan.DialogResult,listShown.Count));
				kit.Lists.CountAnswersToLose=0;
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.OK,"200",1),(formInsPlan.DialogResult,GetGroupNumStored(kit),GetKeys(kit).Distinct().Count()));
				StringAssert.Contains(listShown.Last(),"What you changed after it is not");
			});
		}

		///<summary>New insurance with a carrier typed that did not exist: the first Save made it, so the second must not take it for a carrier chosen by somebody else, nor make another one.</summary>
		[TestMethod]
		public void SaveAgain_OfNewInsuranceWithANewCarrier_ClosesAsSaved() {
			RunWindow(kit => {
				kit.Lists.Documents[EDIT]=MakeEdit(0);
				ServeSave(kit,_carrierNum);
			},(kit,formInsPlan,listShown) => {
				Get<Control>(formInsPlan,"textCarrier").Text="Synthetic New Dental";
				kit.Lists.CountAnswersToLose=10;
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.None,1),(formInsPlan.DialogResult,listShown.Count),string.Join("/",listShown));
				Assert.AreEqual("Synthetic New Dental",(string?)JsonNode.Parse(kit.GetBody())!["Carrier"]!["CarrierName"]);
				kit.Lists.CountAnswersToLose=0;
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.OK,1,1),(formInsPlan.DialogResult,listShown.Count,GetKeys(kit).Distinct().Count()));
			},isNewPlan:true);
		}

		///<summary>Cancel in place of Save: it is taken back, as always, and staff read that it may have been stored. Not after a refusal: nothing was.</summary>
		[TestMethod]
		public void Cancel_OfNewInsurance_AfterALostAnswer_IsSaid() {
			foreach(bool isUnanswered in new[] { true,false }) {
				RunWindow(kit => {
					ServeSave(kit,_carrierNum);
					kit.Serve(ApiOperations.CancelNewInsPlanEdit);
				},(kit,formInsPlan,listShown) => {
					Get<Control>(formInsPlan,"textGroupNum").Text="200";
					if(isUnanswered) {
						kit.Lists.CountAnswersToLose=10;
					}
					else {
						kit.Lists.RefusalNext=InsuranceKit.Refused(422,"validation_failed","The group number is wrong.");
					}
					PressSave(formInsPlan);
					kit.Lists.CountAnswersToLose=0;
					kit.TakeRequests();
					formInsPlan.DialogResult=DialogResult.Cancel;
					typeof(FormInsPlan).GetMethod("FormInsPlan_Closing",INSTANCE)!.Invoke(formInsPlan,new object[] { formInsPlan,new System.ComponentModel.CancelEventArgs() });
					Assert.AreEqual(isUnanswered,listShown.Last().StartsWith("The last save got no answer"),listShown.Last());
					Assert.AreEqual(isUnanswered ? 2 : 1,listShown.Count);
					Assert.AreEqual(1,kit.TakeRequests().Count(x => x.StartsWith("POST ") && x.Contains("9000009")),"Taken back.");
				},isNewPlan:true);
			}
		}

		///<summary>save_stopped, after its first write: the plan looks changed by somebody else, and only the same request finishes the rest.</summary>
		[TestMethod]
		public void SaveAgain_AfterItStoppedPartWay_FinishesIt() {
			RunWindow(kit => ServeSave(kit,_carrierNum),(kit,formInsPlan,listShown) => {
				Get<Control>(formInsPlan,"textGroupNum").Text="200";
				kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(500,"save_stopped","The save stopped");
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.None,1),(formInsPlan.DialogResult,listShown.Count));
				List<string> listKeys=GetKeys(kit);
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.OK,"200",1),(formInsPlan.DialogResult,GetGroupNumStored(kit),GetKeys(kit).Concat(listKeys).Distinct().Count()));
			});
		}

		///<summary>Somebody else's change is refused as before: also when the first Save got no answer because it never arrived.</summary>
		[TestMethod]
		public void SaveAgain_AfterAChangeOfSomebodyElse_IsRefused() {
			foreach(bool isUnanswered in new[] { false,true }) {
				RunWindow(kit => ServeSave(kit,_carrierNum),(kit,formInsPlan,listShown) => {
					Get<Control>(formInsPlan,"textGroupNum").Text="200";
					if(isUnanswered) {
						kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(500,"internal","An error");
						PressSave(formInsPlan);
						Assert.AreEqual(1,listShown.Count);
					}
					kit.Lists.Documents[EDIT]["Plan"]!["GroupNum"]="Theirs";
					PressSave(formInsPlan);
					Assert.AreEqual((DialogResult.None,"Theirs"),(formInsPlan.DialogResult,GetGroupNumStored(kit)));
					StringAssert.Contains(listShown.Last(),"changed in another window or on another computer");
					PressSave(formInsPlan);//refused once more: that Save is over, and nothing of it is kept
					Assert.AreEqual((DialogResult.None,"Theirs"),(formInsPlan.DialogResult,GetGroupNumStored(kit)));
				});
			}
		}

		///<summary>A Save that was refused is no Save without an answer: the next one is a new request, with what the window has then.</summary>
		[TestMethod]
		public void SaveAgain_AfterARefusal_SendsWhatTheWindowHasNow() {
			RunWindow(kit => ServeSave(kit,_carrierNum),(kit,formInsPlan,listShown) => {
				Get<Control>(formInsPlan,"textGroupNum").Text="200";
				kit.Lists.RefusalNext=InsuranceKit.Refused(422,"validation_failed","The group number is wrong.");
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.None,1),(formInsPlan.DialogResult,listShown.Count));
				Get<Control>(formInsPlan,"textGroupNum").Text="300";
				PressSave(formInsPlan);
				Assert.AreEqual((DialogResult.OK,"300",1),(formInsPlan.DialogResult,GetGroupNumStored(kit),listShown.Count));
			});
		}
		#endregion Save again after no answer

		///<summary>Edit Carrier for a new one: the first Save made it and its answer was lost, so the second goes with the same key. It made a second carrier.</summary>
		[TestMethod]
		public void NewCarrier_SavedAgainAfterALostAnswer_IsThereOnce() {
			ApiTestKit.MakeCertificates();
			try {
				using InsuranceKit kit=new InsuranceKit();
				BoxStop boxStop=BoxlessWindow.Run(() => {
					using FormCarrierEdit formCarrierEdit=new FormCarrierEdit { IsNew=true,CarrierCur=InsuranceKit.Filled(new Carrier()) };
					BoxlessWindow.Call(formCarrierEdit,"FormCarrierEdit_Load");
					BoxlessWindow.Get<Control>(formCarrierEdit,"textCarrierName").Text="Synthetic Twice Dental";
					kit.Rows.CountAnswersToLose=10;//the transport's own tries too
					Assert.Throws<TargetInvocationException>(() => BoxlessWindow.Call(formCarrierEdit,"butSave_Click"));//at the message
					Assert.AreEqual(DialogResult.None,formCarrierEdit.DialogResult);
					kit.Rows.CountAnswersToLose=0;
					BoxlessWindow.Call(formCarrierEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formCarrierEdit.DialogResult);
					Assert.AreNotEqual(0,formCarrierEdit.CarrierCur.CarrierNum);
				});
				Assert.AreEqual(BoxStop.None,boxStop);
				Assert.AreEqual(1,GetKeys(kit).Distinct().Count());
			}
			finally {
				ApiTestKit.AssemblyCleanup();
				UserGroupAttaches.RefreshCache();//the kit has filled them
				GroupPermissions.RefreshCache();
			}
		}

		///<summary>Label asked for a label of carrier 0.</summary>
		[TestMethod]
		public void Label_OfAPlanWithoutACarrier_SaysSo() {
			RunWindow(kit => kit.Lists.Documents[EDIT]=MakeEdit(0),(kit,formInsPlan,listShown) => {
				Assert.AreEqual("",GetText(formInsPlan,"textCarrier"));
				kit.TakeRequests();
				List<string> listMessages=new List<string>();
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible).ToList()) {
						listMessages.Add(string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text)));
						form.Close();
					}
				};
				timer.Start();
				typeof(FormInsPlan).GetMethod("butLabel_Click",INSTANCE)!.Invoke(formInsPlan,new object[] { formInsPlan,EventArgs.Empty });
				timer.Stop();
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"Please enter a carrier first.");
				Assert.AreEqual("",string.Join(" | ",listShown));
				kit.AssertRequests();
			});
		}

		[TestMethod]
		public void PlanThatIsGone_IsSaid_AndTheWindowCloses() {
			RunWindow(kit => kit.Lists.Documents.Remove(EDIT),(kit,formInsPlan,listShown) => {
				Assert.AreEqual(DialogResult.Cancel,formInsPlan.DialogResult);
				StringAssert.Contains(listShown.Single(),"no longer exists");
			});
			RunWindow(kit => kit.Lists.RefusalNextRead=InsuranceKit.Refused(503,"unavailable","The service is stopping."),(kit,formInsPlan,listShown) => {
				Assert.AreEqual(DialogResult.Cancel,formInsPlan.DialogResult);
				Assert.AreEqual(1,listShown.Count);
			});
		}
	}
}
