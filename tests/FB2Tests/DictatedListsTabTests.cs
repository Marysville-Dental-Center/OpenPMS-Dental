// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): dictated treatment and orders in the Chart module's Dictation tab, the real module on the scratch database
// (Fb2Db). What Add to Chart writes is compared with what the module's own buttons and its Set Complete write; what is charged is shown before; nothing that is not ticked is
// planned or completed; and an order writes nothing until the window it filled was saved with its own Save. Synthetic patients, made-up procedure codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using UiRefreshTests;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class DictatedListsTabTests {
		private const string CROWN=DictatedTreatmentDbTests.CROWN;
		private const string FILLING=DictatedTreatmentDbTests.FILLING_TWO;
		private const string MOUTH=DictatedTreatmentDbTests.MOUTH;
		private const string SAID="Crown on fourteen planned. Filling on three completed. All of the mouth done. Follow up later.";
		private static long _provNum;

		[TestInitialize]
		public void TestInitialize() {
			new DictatedTreatmentDbTests().TestInitialize();
		}

		#region Kit
		private static void LogIn() {
			Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate,EnumPermType.ProcCompleteEdit,EnumPermType.ProcedureNoteFull,EnumPermType.ProcExistingEdit,
				EnumPermType.ProcCompleteNote,EnumPermType.ProcCompleteStatusEdit,EnumPermType.AppointmentCreate,EnumPermType.AppointmentEdit,EnumPermType.RefAttachAdd);
		}

		///<summary>The Chart of a new patient with insurance, on its Dictation tab. actionBefore: with the patient, before the Chart is there.</summary>
		private static long Run(Action<ObservationStage,long> action,Action<long>? actionBefore=null) {
			long patNum=0;
			StaRunner.Run(() => {
				Fb2Db.Begin();//the culture and the connection of this thread
				LogIn();
				_provNum=DictatedTreatmentDbTests.NewProvider();
				patNum=DictatedTreatmentDbTests.NewPatient(_provNum);
				actionBefore?.Invoke(patNum);
				DictatedExamDbTests.RunChart(patNum,controlChart => {
					using ObservationStage observationStage=new ObservationStage(controlChart);
					observationStage.Open();
					action(observationStage,patNum);
				});
			});
			return patNum;
		}

		private static void Plan(long patNum,params (string procCode,string toothNum,string surf)[] arrayPlanned) {
			ObservationItems observationItems=DictatedTreatmentDbTests.Dictate(patNum,arrayPlanned.Select(x => DictatedTreatmentDbTests.Planned(x.procCode,x.toothNum,x.surf)).ToArray());
			DictatedTreatmentDbTests.SaveAll(observationItems,_provNum);
		}

		private static System.Text.Json.Nodes.JsonObject Planned(string procCode,string teeth="",string surfaces="",string note="") {
			return DictatedDraftKit.Item(SAID,"PlannedTreatment","Crown on fourteen planned",procCode,teeth,surfaces,note:note);
		}

		private static System.Text.Json.Nodes.JsonObject Completed(string procCode,string teeth="",string surfaces="",string note="") {
			return DictatedDraftKit.Item(SAID,"CompletedTreatment","Filling on three completed",procCode,teeth,surfaces,note:note);
		}

		private static string Statuses(long patNum) {
			return DictatedTreatmentDbTests.Statuses(patNum);
		}

		private static string Text(ObservationStage stage,string field) {
			return ((Control)typeof(ChartDictationControl).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stage.Tab)!).Text;
		}
		#endregion Kit

		#region Treatment
		///<summary>The same treatment on two patients: with the Chart's buttons and its Set Complete, and dictated in the tab. The same rows in every table, every column.</summary>
		[TestMethod]
		public void AddToChart_WritesWhatTheChartWrites() {
			StaRunner.Run(() => {
				Fb2Db.Begin();
				LogIn();
				long provNum=DictatedTreatmentDbTests.NewProvider();
				long patNumChart=DictatedTreatmentDbTests.NewPatient(provNum);
				long patNumTab=DictatedTreatmentDbTests.NewPatient(provNum);
				foreach(long patNum in new[] { patNumChart,patNumTab }) {
					DictatedExamDbTests.RunChart(patNum,controlChart => {
						DictatedExamDbTests.Press(controlChart,FILLING,ProcStat.TP,"MO","3");
						DictatedExamDbTests.Press(controlChart,MOUTH,ProcStat.TP,"");
					});
				}
				DictatedExamDbTests.RunChart(patNumChart,controlChart => {
					DictatedExamDbTests.Press(controlChart,CROWN,ProcStat.TP,"","14");
					DictatedTreatmentDbTests.SetComplete(controlChart,FILLING);
					DictatedTreatmentDbTests.SetComplete(controlChart,MOUTH);
				});
				DictatedExamDbTests.RunChart(patNumTab,controlChart => {
					using ObservationStage stage=new ObservationStage(controlChart);
					stage.Open();
					stage.Add(DictatedDraftKit.Treatment(patNumTab,SAID,new[] { Planned(CROWN,"14"),Completed(FILLING,"3","MO"),Completed(MOUTH) }),provNum);
					Assert.IsTrue(stage.Lines.All(x => x.IsTicked));
					stage.Click("butAdd");
					Assert.AreEqual("",string.Join("/",stage.ListMessages));
					Assert.AreEqual(0,stage.Lines.Count);
				});
				Assert.AreEqual(FILLING+" C; "+MOUTH+" C; "+CROWN+" TP",Statuses(patNumTab));
				Assert.AreEqual(DictatedTreatmentDbTests.GetAll(patNumChart),DictatedTreatmentDbTests.GetAll(patNumTab));
			});
		}

		[TestMethod]
		public void WhatWillBeCharged_IsShownBefore_AndOnlyWhatIsTickedIsDone() {
			long patNum=Run((stage,patNumRun) => {
				CultureInfo.CurrentCulture=new CultureInfo("en-US",false);
				stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Planned(CROWN,"14"),Completed(FILLING,"3","MO"),Completed(MOUTH),Completed(CROWN,"30") },
					new[] { "Which visit first?" }),_provNum);
				string before=Statuses(patNumRun);
				Assert.AreEqual(FILLING+" TP; "+MOUTH+" TP",before,"Nothing before Add to Chart.");
				double feeFilling=stage.Line("3").Fee;
				double feeMouth=stage.Line("Mouth").Fee;
				Assert.IsTrue(feeFilling>0 && feeMouth>0);
				Assert.AreEqual("To plan: 1. To set complete: 2, "+(feeFilling+feeMouth).ToString("c")+". 1 not ticked",Text(stage,"labelSummary"));
				Assert.AreEqual("Add to Chart (3)",Text(stage,"butAdd"));
				stage.Tick("Mouth");
				Assert.AreEqual("To plan: 1. To set complete: 1, "+feeFilling.ToString("c")+". 2 not ticked",Text(stage,"labelSummary"));
				StringAssert.Contains(stage.Line("3").EffectText,"fee "+feeFilling.ToString("c"));
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual("30 Mouth",string.Join(" ",stage.Lines.Where(x => x.IsEntry).Select(x => x.PlaceText).OrderBy(x => x,StringComparer.Ordinal)),"What is not ticked stays.");
				Assert.IsFalse(stage.Line("Mouth").IsTicked,"Unticked by hand, and not ticked again by itself.");
				stage.Click("butAdd");
			},patNumRun => Plan(patNumRun,(FILLING,"3","MO"),(MOUTH,"","")));
			Assert.AreEqual(FILLING+" C; "+MOUTH+" TP; "+CROWN+" TP",Statuses(patNum));
		}

		///<summary>Another computer completed, changed or deleted it while the line waited.</summary>
		[TestMethod]
		public void AnotherComputerMeanwhile_NothingIsDoneTwice() {
			foreach((string sql,string expected) in new[] { ("UPDATE procedurelog SET ProcStatus=2",FILLING+" C"),("UPDATE procedurelog SET ToothNum='4'",FILLING+" TP"),
				("DELETE FROM procedurelog","") })
			{
				long patNum=Run((stage,patNumRun) => {
					stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Completed(FILLING,"3","MO") }),_provNum);
					Assert.IsTrue(stage.Lines.Single().IsTicked);
					Fb2Db.Execute(sql+" WHERE PatNum="+patNumRun);
					stage.Click("butAdd");
					Assert.IsFalse(stage.Lines.Single().IsTicked);
					StringAssert.Contains(string.Join("/",stage.Lines.Single().ListMarks),"Look at this line again");
				},patNumRun => Plan(patNumRun,(FILLING,"3","MO")));
				Assert.AreEqual(expected,Statuses(patNum),sql);
			}
		}

		[TestMethod]
		public void TwoPresses_AnotherPatient_AndALogOff() {
			long patNumOther=0;
			long patNum=Run((stage,patNumRun) => {
				patNumOther=DictatedTreatmentDbTests.NewPatient(_provNum);
				stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Completed(FILLING,"3","MO"),Planned(CROWN,"14") }),_provNum);
				stage.Chart.ModuleSelected(patNumOther);
				Assert.AreEqual(0,stage.Lines.Count,"Another patient's chart shows none of it.");
				stage.Click("butAdd");
				stage.Chart.ModuleSelected(patNumRun);
				Assert.AreEqual(2,stage.Lines.Count);
				stage.Click("butAdd");
				stage.Click("butAdd");
				stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Planned(CROWN,"15") }),_provNum);
				stage.Host.Stop();
				Assert.AreEqual(0L,stage.Chart.Observations_PatNumPending);
			},patNumRun => Plan(patNumRun,(FILLING,"3","MO")));
			Assert.AreEqual(FILLING+" C; "+CROWN+" TP",Statuses(patNum));
			Assert.AreEqual("",Statuses(patNumOther));
		}

		///<summary>What was said goes into the group note of its visit: of today, and of the appointment's day of a procedure completed with that date.</summary>
		[TestMethod]
		public void WhatWasSaid_GoesIntoTheNoteOfItsVisit() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Planned(CROWN,"14",note:"shade A2"),Completed(MOUTH,note:"tolerated well") },null,new[] {
					Sentence("Crown planned, shade A2.","Crown on fourteen planned"),Sentence("Follow up later.","Follow up later") }),_provNum);
				Assert.AreEqual("Follow up later.",stage.Lines.Single(x => x.KindText=="For the note").DescriptionText,"What a line says already is not offered again.");
				stage.Tick("Mouth");
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual(0,stage.Lines.Count);
			},patNumRun => {
				Plan(patNumRun,(MOUTH,"",""));
				Appointment appointment=AppointmentT.CreateAppointment(patNumRun,DateTime.Today.AddDays(-3).AddHours(9),1,_provNum);
				Fb2Db.Execute("UPDATE procedurelog SET AptNum="+appointment.AptNum+" WHERE PatNum="+patNumRun);
				MakeGroupNote(patNumRun,DateTime.Today,"Today.");
				MakeGroupNote(patNumRun,DateTime.Today.AddDays(-3),"Earlier.");
			});
			Assert.AreEqual("Earlier.|"+"Mouth "+MOUTH+", completed: tolerated well",Note(patNum,DateTime.Today.AddDays(-3)));
			Assert.AreEqual("Today.|"+"#14 "+CROWN+", planned: shade A2|Follow up later.",Note(patNum,DateTime.Today));

			System.Text.Json.Nodes.JsonObject Sentence(string text,string quote) {
				return new System.Text.Json.Nodes.JsonObject { ["Text"]=text,["Quotes"]=new System.Text.Json.Nodes.JsonArray(DictatedDraftKit.Quote(SAID,quote)),["Verified"]=true };
			}
		}

		private static void MakeGroupNote(long patNum,DateTime date,string note) {
			Procedures.Insert(new Procedure { PatNum=patNum,ProcStatus=ProcStat.EC,ProcDate=date,DateEntryC=DateTime.Now,ProvNum=_provNum,
				CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode),Note=note });
		}

		private static string Note(long patNum,DateTime date) {
			return Fb2Db.Scalar("SELECT Note FROM procnote WHERE PatNum="+patNum+" AND ProcNum=(SELECT ProcNum FROM procedurelog WHERE PatNum="+patNum+" AND CodeNum="
				+ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode)+" AND ProcDate="+POut.Date(date)+") ORDER BY EntryDateTime DESC,ProcNoteNum DESC LIMIT 1")
				.Replace("\r\n","|").Replace("\n","|");
		}

		///<summary>A question of several planned procedures, answered with the menu under it.</summary>
		[TestMethod]
		public void WhichPlannedProcedure_IsChosenInTheTab() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Completed(FILLING,"3") }),_provNum);
				Assert.IsFalse(stage.Lines.Single().IsTicked);
				stage.Select("3");
				ChartLineChoice chartLineChoice=stage.Tab.LineSelectedNow!.ListChoices.Single(x => x.ListOptions.Count>0);
				((Delegate)typeof(ChartDictationControl).GetField("ChoiceClick",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stage.Tab)!).DynamicInvoke(chartLineChoice.ListOptions[0]);
				if(!stage.Lines.Single().IsTicked) {
					stage.Tick("3");
				}
				Assert.IsTrue(stage.Lines.Single().IsSetComplete);
				stage.Click("butAdd");
			},patNumRun => Plan(patNumRun,(FILLING,"3","MO"),(FILLING,"3","DO")));
			Assert.AreEqual(FILLING+" C; "+FILLING+" TP",Statuses(patNum));
		}

		///<summary>Charting into a plan that is selected: planned treatment goes there, as with the Chart's buttons.</summary>
		[TestMethod]
		public void TheTreatmentPlanSelected_GetsIt() {
			long treatPlanNum=0;
			long patNum=Run((stage,patNumRun) => {
				DictatedExamDbTests.GetField<OpenPmsDental.UI.CheckBox>(stage.Chart,"checkTreatPlans").Checked=true;
				DictatedExamDbTests.Call(stage.Chart,"FillTreatPlans");
				OpenPmsDental.UI.GridOD gridTreatPlans=DictatedExamDbTests.GetField<OpenPmsDental.UI.GridOD>(stage.Chart,"gridTreatPlans");
				List<TreatPlan> listTreatPlans=DictatedExamDbTests.GetField<List<TreatPlan>>(stage.Chart,"_listTreatPlans");
				gridTreatPlans.SetAll(false);
				gridTreatPlans.SetSelected(listTreatPlans.FindIndex(x => x.TreatPlanNum==treatPlanNum),true);
				stage.Open();
				stage.Add(DictatedDraftKit.Treatment(patNumRun,SAID,new[] { Planned(CROWN,"14") }),_provNum);
				stage.Click("butAdd");
			},patNumRun => {
				Plan(patNumRun,(FILLING,"3","MO"));
				treatPlanNum=TreatPlans.Insert(new TreatPlan { PatNum=patNumRun,Heading="Another plan",TPStatus=TreatPlanStatus.Inactive,DateTP=DateTime.Today,TPType=TreatPlanType.Insurance });
			});
			Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM treatplanattach INNER JOIN procedurelog ON procedurelog.ProcNum=treatplanattach.ProcNum WHERE TreatPlanNum="+treatPlanNum
				+" AND CodeNum="+ProcedureCodes.GetCodeNum(CROWN)+" AND PatNum="+patNum));
		}
		#endregion Treatment

		#region Orders
		private const string SAID_STEPS="Crown on fourteen in two weeks. Call about the insurance. Refer to Doctor Fictional for the implant. Prescribe amoxicillin.";

		///<summary>Shows the window as the program does, off the screen, does something in it once it is there, and gives how it closed.</summary>
		private static DialogResult Show(Form form,Action action) {
			Exception? exception=null;
			form.StartPosition=FormStartPosition.Manual;
			form.Shown+=(sender,e) => {
				form.Location=new Point(-10000,-10000);
				form.BeginInvoke(() => {
					try {
						action();
					}
					catch(Exception ex) {
						exception=ex;
					}
					if(form.Visible) {
						form.Close();
					}
				});
			};
			form.ShowDialog();
			if(exception!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
			}
			return form.DialogResult;
		}

		private static Control Find(Form form,string name) {
			return form.Controls.Find(name,searchAllChildren:true).Single();
		}

		private static void Press(Form form,string name) {
			Control control=Find(form,name);
			control.GetType().GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new[] { typeof(EventArgs) },null)!.Invoke(control,new object[] { EventArgs.Empty });
		}

		private static void Open(ObservationStage stage,string kindText) {
			stage.Tab.SelectLine(stage.Lines.First(x => x.KindText==kindText).Key);
			List<ChartLineChoice> listChoices=(List<ChartLineChoice>)typeof(ChartDictationControl).GetField("_listChoices",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stage.Tab)!;
			Assert.IsFalse(listChoices.Any(x => x.IsMain),"Open has its own button, and no second one above the list's");
			stage.Click("butOpen");
		}

		private static string CountRows(long patNum) {
			return string.Join(" ",new[] { "SELECT COUNT(*) FROM appointment WHERE PatNum="+patNum,"SELECT COUNT(*) FROM task WHERE ObjectType=1 AND KeyNum="+patNum,
				"SELECT COUNT(*) FROM labcase WHERE PatNum="+patNum,"SELECT COUNT(*) FROM refattach WHERE PatNum="+patNum,"SELECT COUNT(*) FROM allergy WHERE PatNum="+patNum,
				"SELECT COUNT(*) FROM medicationpat WHERE PatNum="+patNum,"SELECT COUNT(*) FROM disease WHERE PatNum="+patNum }.Select(Fb2Db.Scalar));
		}

		private static DictationListResult Steps(long patNum) {
			return DictatedDraftKit.Steps(patNum,SAID_STEPS,new[] { DictatedDraftKit.Step(SAID_STEPS,"Appointment","Crown #14","Crown on fourteen in two weeks","in two weeks",CROWN),
				DictatedDraftKit.Step(SAID_STEPS,"Task","Call about the insurance","Call about the insurance"),
				DictatedDraftKit.Step(SAID_STEPS,"Referral","Implant","Refer to Doctor Fictional for the implant") });
		}

		[TestMethod]
		public void AnAppointment_FillsEditAppointment_AndOnlyItsSaveSavesIt() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Steps(patNumRun),0);
				Assert.AreEqual("0 0 0 0 0 0 0",CountRows(patNumRun),"A draft writes nothing.");
				Assert.AreEqual("3 to open, 1 not read",Text(stage,"labelSummary"));
				string note="";
				int countAttached=0;
				string noteInDatabase="not read";
				stage.Chart.FuncShowOrderWindow=form => Show(form,() => {
					note=Find(form,"textNote").Text;
					countAttached=((OpenPmsDental.UI.GridOD)Find(form,"gridProc")).SelectedIndices.Length;
					noteInDatabase=Fb2Db.Scalar("SELECT Note FROM appointment WHERE PatNum="+patNumRun);
				});
				Open(stage,"Appointment");
				Assert.AreEqual("Crown #14\r\nWhen: in two weeks",note.Replace("\r\n","\n").Replace("\n","\r\n"));
				Assert.AreEqual(1,countAttached,"The planned crown, and not the filling.");
				Assert.AreEqual("",noteInDatabase,"What was said is in the window's field only.");
				Assert.AreEqual("0 0 0 0 0 0 0",CountRows(patNumRun),"Cancelled: gone again.");
				Assert.IsTrue(stage.Lines.Any(x => x.KindText=="Appointment"),"And its line waits.");
				stage.Chart.FuncShowOrderWindow=form => Show(form,() => Press(form,"butSave"));
				Open(stage,"Appointment");
				Assert.IsFalse(stage.Lines.Any(x => x.KindText=="Appointment"),"Saved: the line is done.");
				Assert.AreEqual(3,stage.Lines.Count);
			},patNumRun => Plan(patNumRun,(CROWN,"14",""),(FILLING,"3","MO")));
			Assert.AreEqual("1 0 0 0 0 0 0",CountRows(patNum));
			Assert.AreEqual(((int)ApptStatus.Planned).ToString()+" 1",Fb2Db.Scalar("SELECT CONCAT(AptStatus,' ',(SELECT COUNT(*) FROM procedurelog WHERE PlannedAptNum=appointment.AptNum)) FROM appointment "
				+"WHERE PatNum="+patNum));
		}

		[TestMethod]
		public void ATask_FillsEditTask() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Steps(patNumRun),0);
				bool isToSave=false;
				List<string> listDescripts=new List<string>();
				stage.Chart.FuncShowOrderWindow=form => Show(form,() => {
					if(form is FormTaskListSelect) {
						Press(form,"butOK");
						return;
					}
					listDescripts.Add(Find(form,"textDescript").Text+"|"+((FormTaskEdit)form).TaskCur.KeyNum);
					if(isToSave) {
						Press(form,"butSave");
					}
				});
				Open(stage,"Task");
				Assert.AreEqual("0 0 0 0 0 0 0",CountRows(patNumRun));
				Assert.IsTrue(stage.Lines.Any(x => x.KindText=="Task"));
				isToSave=true;
				Open(stage,"Task");
				Assert.IsFalse(stage.Lines.Any(x => x.KindText=="Task"));
				CollectionAssert.AreEqual(new[] { "Call about the insurance|"+patNumRun,"Call about the insurance|"+patNumRun },listDescripts);
			},patNumRun => {
				DefT.CreateDefinition(DefCat.TaskPriorities,"Normal",itemValue:"D");
				TaskLists.Insert(new TaskList { Descript="Front desk",ObjectType=TaskObjectType.Patient,DateTimeEntry=DateTime.Now });
			});
			Assert.AreEqual("0 1 0 0 0 0 0",CountRows(patNum));
			Assert.AreEqual("Call about the insurance",Fb2Db.Scalar("SELECT Descript FROM task WHERE ObjectType=1 AND KeyNum="+patNum));
		}

		[TestMethod]
		public void AReferral_OpensThePatientsReferrals_WithTheSourceThatWasNamed() {
			long referralNum=0;
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Steps(patNumRun),0);
				List<string> listOpened=new List<string>();
				bool isToSave=false;
				stage.Chart.ActionShowReferrals=frmReferralsPatient => {
					listOpened.Add(frmReferralsPatient.PatNum+" "+frmReferralsPatient.ReferralNumNew+" "+frmReferralsPatient.NoteNew);
					frmReferralsPatient.RefAttachNumNew=isToSave ? 1 : 0;
				};
				Open(stage,"Referral");
				Assert.IsTrue(stage.Lines.Any(x => x.KindText=="Referral"),"Closed without a new one: the line waits.");
				isToSave=true;
				Open(stage,"Referral");
				Assert.IsFalse(stage.Lines.Any(x => x.KindText=="Referral"));
				Assert.AreEqual(patNumRun+" "+referralNum+" Implant",listOpened[0]);
				//What is left was only said.
				IChartLine chartLine=stage.Lines.Single(x => x.KindText=="Prescription");
				Assert.AreEqual(0,chartLine.ListChoices.Count);
				StringAssert.Contains(chartLine.WordsText,"amoxicillin");
			},patNumRun => {
				referralNum=Referrals.Insert(new Referral { LName="Fictional",FName="Pat",IsDoctor=true,BusinessName="" });
				Cache.Refresh(InvalidType.Referral);
			});
			Assert.AreEqual("0 0 0 0 0 0 0",CountRows(patNum));
		}

		///<summary>The window itself, with a real new "referred to": saved by its Save, or not at all.</summary>
		[TestMethod]
		public void TheNewReferredTo_IsSavedByItsWindow() {
			StaRunner.Run(() => {
				Fb2Db.Begin();
				LogIn();
				_provNum=DictatedTreatmentDbTests.NewProvider();
				long patNum=DictatedTreatmentDbTests.NewPatient(_provNum);
				long referralNum=Referrals.Insert(new Referral { LName="Sampleton",FName="Robin",IsDoctor=true,BusinessName="" });
				Cache.Refresh(InvalidType.Referral);
				foreach(bool isToSave in new[] { false,true }) {
					FrmReferralsPatient frmReferralsPatient=new FrmReferralsPatient { PatNum=patNum,NoteNew="Implant #19",ReferralNumNew=referralNum };
					string noteShown="";
					using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
					timer.Tick+=(sender,e) => {
						foreach(Form form in Application.OpenForms.Cast<Form>().ToList()) {
							form.Location=new Point(-10000,-10000);
							object? content=form.Controls.OfType<System.Windows.Forms.Integration.ElementHost>().Select(x => x.Child).FirstOrDefault()
								??form.Controls.Cast<Control>().SelectMany(x => x.Controls.OfType<System.Windows.Forms.Integration.ElementHost>()).Select(x => x.Child).FirstOrDefault();
							if(content is FrmRefAttachEdit frmRefAttachEdit) {
								noteShown=frmRefAttachEdit.RefAttachCur.Note;
								Assert.AreEqual(0L,frmRefAttachEdit.RefAttachCur.RefAttachNum);
								if(isToSave) {
									typeof(FrmRefAttachEdit).GetMethod("butSave_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmRefAttachEdit,new object?[] { null,EventArgs.Empty });
								}
								else {
									form.Close();
								}
								return;
							}
							if(content is FrmReferralsPatient && noteShown!="") {
								timer.Stop();
								form.Close();
								return;
							}
						}
					};
					timer.Start();
					frmReferralsPatient.ShowDialog();
					timer.Stop();
					Assert.AreEqual("Implant #19",noteShown);
					Assert.AreEqual(isToSave,frmReferralsPatient.RefAttachNumNew!=0);
					Assert.AreEqual(isToSave ? "1" : "0",Fb2Db.Scalar("SELECT COUNT(*) FROM refattach WHERE PatNum="+patNum));
				}
				Assert.AreEqual("Implant #19 "+(int)ReferralType.RefTo+" "+referralNum,Fb2Db.Scalar("SELECT CONCAT(Note,' ',RefType,' ',ReferralNum) FROM refattach WHERE PatNum="+patNum));
				StringAssert.Contains(Fb2Db.Scalar("SELECT LogText FROM securitylog WHERE PatNum="+patNum+" AND PermType="+(int)EnumPermType.RefAttachAdd),"Referred To ");
			});
		}

		[TestMethod]
		public void ALabCase_FillsEditLabCase() {
			const string said="Zirconia crown on fourteen, shade A2, due in ten days";
			long aptNum=0;
			long patNum=Run((stage,patNumRun) => {
				stage.Add(DictatedDraftKit.Lab(patNumRun,said,"Crown","14","Zirconia","A2","in ten days","","Light contact?"),0);
				StringAssert.Contains(stage.Lines.Single().EffectText,DateTime.Today.AddDays(10).ToShortDateString());
				bool isToSave=false;
				string shown="";
				string inDatabase="";
				stage.Chart.FuncShowOrderWindow=form => Show(form,() => {
					shown=Find(form,"textInstructions").Text.Replace("\r\n","|").Replace("\n","|")+" "+Find(form,"textDateDue").Text+" "+ListControlCount(form);
					StringAssert.Contains(Find(form,"labelDictated").Text,"Light contact?");
					inDatabase=Fb2Db.Scalar("SELECT CONCAT(Instructions,AptNum) FROM labcase WHERE PatNum="+patNumRun);
					Assert.IsTrue(((FormLabCaseEdit)form).HasUnsavedChanges(),"Another patient does not close it without a question.");
					if(isToSave) {
						Press(form,"butSave");
					}
				});
				Open(stage,"Lab case");
				Assert.AreEqual("Restoration: Crown|Teeth: 14|Material: Zirconia|Shade: A2 "+DateTime.Today.AddDays(10).ToShortDateString()+" "+DateTime.Today.ToShortTimeString()+" 0",shown);
				Assert.AreEqual("0",inDatabase,"In the window's fields only.");
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM labcase WHERE PatNum="+patNumRun));
				Assert.AreEqual(1,stage.Lines.Count);
				isToSave=true;
				Open(stage,"Lab case");
				Assert.AreEqual(0,stage.Lines.Count);
			},patNumRun => {
				Fb2Db.Execute("UPDATE laboratory SET IsHidden=1");
				Laboratories.Insert(new Laboratory { Description="Fictional Dental Lab" });
				aptNum=AppointmentT.CreateAppointment(patNumRun,DateTime.Today.AddHours(9),1,_provNum).AptNum;
			});
			Assert.AreEqual(aptNum.ToString(),Fb2Db.Scalar("SELECT AptNum FROM labcase WHERE PatNum="+patNum));
			StringAssert.Contains(Fb2Db.Scalar("SELECT Instructions FROM labcase WHERE PatNum="+patNum),"Material: Zirconia");

			string ListControlCount(Form form) {
				return ((OpenPmsDental.UI.ListBox)Find(form,"listLab")).SelectedIndex.ToString();
			}
		}

		[TestMethod]
		public void MedicalHistory_ShowsTheWordsBesideTheList_AndEntersNothing() {
			const string said="Allergic to penicillin. Takes lisinopril.";
			long patNum=Run((stage,patNumRun) => {
				stage.Add(DictatedDraftKit.Flags(patNumRun,said,DictatedDraftKit.Flag(said,"Allergy","Penicillin","Allergic to penicillin"),
					DictatedDraftKit.Flag(said,"Medication","Lisinopril","Takes lisinopril","Which dose?")),0);
				List<string> listShown=new List<string>();
				bool isToSave=false;
				stage.Chart.FuncShowOrderWindow=form => Show(form,() => {
					OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)Find(form,"tabControlFormMedical");
					OpenPmsDental.UI.GridOD gridDictated=tabControl.SelectedTab.Controls.OfType<OpenPmsDental.UI.GridOD>().Single(x => x.Name.StartsWith("gridDictated",StringComparison.Ordinal));
					listShown.Add(tabControl.SelectedTab.Name+": "+string.Join(";",gridDictated.ListGridRows.Select(x => x.Cells[0].Text+" "+x.Note.Replace("\r\n","|"))));
					if(isToSave) {
						((RadioButton)Find(form,"radioMedsDocumentedYes")).Checked=false;//it asks for a practice's imported EHR codes
						Press(form,"butSave");
					}
				});
				Open(stage,"Medication");
				Assert.AreEqual(2,stage.Lines.Count,"Cancelled: it waits.");
				isToSave=true;
				Open(stage,"Medication");
				Open(stage,"Allergy");
				Assert.AreEqual(0,stage.Lines.Count);
				CollectionAssert.AreEqual(new[] { "tabMedications: Lisinopril \"Takes lisinopril\"|Which dose?","tabMedications: Lisinopril \"Takes lisinopril\"|Which dose?",
					"tabAllergies: Penicillin \"Allergic to penicillin\"" },listShown);
			});
			Assert.AreEqual("0 0 0 0 0 0 0",CountRows(patNum),"The program entered nothing.");
		}

		///<summary>The permission of a window is that window's: without it nothing opens, and the line waits.</summary>
		[TestMethod]
		public void WithoutThePermission_NothingOpens() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Steps(patNumRun),0);
				Fb2Db.LogInWith(EnumPermType.Setup);
				Assert.IsFalse(Security.IsAuthorized(EnumPermType.AppointmentCreate,suppressMessage:true));
				int countShown=0;
				stage.Chart.FuncShowOrderWindow=form => {
					countShown++;
					return DialogResult.Cancel;
				};
				ODBuild.IsUnitTest=true;
				Open(stage,"Appointment");
				Assert.AreEqual(0,countShown);
				Assert.AreEqual(4,stage.Lines.Count);
			});
			Assert.AreEqual("0 0 0 0 0 0 0",CountRows(patNum));
		}

		///<summary>Leaving the patient asks about lines to open too; thrown away, the recordings stay in Dictations.</summary>
		[TestMethod]
		public void LeavingThePatient_AsksAboutOrdersToo() {
			Run((stage,patNumRun) => {
				long patNumOther=DictatedTreatmentDbTests.NewPatient(_provNum);
				stage.Add(Steps(patNumRun),0);
				Assert.IsFalse(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				StringAssert.Contains(stage.ListQuestions.Single(),"4 lines");
				StringAssert.Contains(stage.ListQuestions.Single(),"stays in Dictations");
				stage.QueueAnswers.Enqueue(ChartLeaveAnswer.ThrowAway);
				Assert.IsTrue(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				Assert.AreEqual(0,stage.Lines.Count);
				stage.Add(Steps(patNumRun),0);
				Assert.AreEqual(4,stage.Lines.Count,"Opened again from Dictations.");
			});
		}
		#endregion Orders
	}
}
