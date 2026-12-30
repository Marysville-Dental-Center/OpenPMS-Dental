// Tasks and commlogs: the commlogs, typed in their windows or written by what another window did. No e-mail or text message goes out: what is written is the entry alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.TasksCommlogRows;
using static ApiTrialTests.Actions.TasksCommlogWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class TasksCommlogCommlogActions {
		private const string NOT_MADE="It was done, but its commlog was not made:";

		///<summary>The old commlog without a patient.</summary>
		private const long OF_REFERRAL=7002201;

		public static readonly TrialAction[] Actions=new[] {
			#region The Commlog window
			new TrialAction("A commlog is written",ArrangePatient,x => EditCommlog(x,GetNew(x),form => {
				Type(form,"textNote","Asked about the bill, will call again");
				Select(form,"listMode",(int)CommItemMode.InPerson);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A commlog is written with the time it ended",ArrangePatient,x => {
				Commlog commlog=GetNew(x);
				commlog.DateTimeEnd=DateTime.Today.AddHours(9).AddMinutes(20);
				EditCommlog(x,commlog,form => {
					Type(form,"textNote","Asked about the bill, for twenty minutes");
					Press(form,"butSave_Click");
				});
			}),
			new TrialAction("A commlog is signed",ArrangePatient,x => {
				EditCommlog(x,GetNew(x),form => {
					Type(form,"textNote","Agreed to pay in three parts");
					Sign(form);
					Press(form,"butSave_Click");
				});
				Commlog commlog=Commlogs.Refresh(x.Keys["patient"]).OrderBy(y => y.CommlogNum).Last();
				using OpenPmsDental.UI.SignatureBoxWrapper signatureBoxWrapper=new OpenPmsDental.UI.SignatureBoxWrapper();
				signatureBoxWrapper.FillSignature(commlog.SigIsTopaz,commlog.UserNum.ToString()+commlog.CommDateTime+commlog.Mode_+commlog.SentOrReceived+commlog.Note,commlog.Signature);//FrmCommItem.GetSignatureKey
				x.Say("Signed",commlog.Signature!="");
				x.Say("The signature is valid",signatureBoxWrapper.IsValid);
			}),
			new TrialAction("A commlog that was on its way when the program closed is sent again at the next start",ArrangePatient,x => {
				Commlog commlog=GetNew(x);
				commlog.Note="Asked about the bill, the program was closing";
				if(!TaskCalls.IsOn()) {//nothing is on its way without the API: the window has saved it
					Commlogs.Insert(commlog,CommlogOrigin.Window);
					SecurityLogs.MakeLogEntry(EnumPermType.CommlogCreate,commlog.PatNum,"");//as the window
					return;
				}
				CommlogsKept commlogsKept=new CommlogsKept(x.Folder,"trial",Security.CurUser.UserNum,TimeProvider.System);
				JsonObject body=(JsonObject)typeof(CommlogSaves).GetMethod("MakeNew",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { commlog })!;
				if(!commlogsKept.Keep(commlog,body,Guid.NewGuid().ToString("D")) || commlogsKept.SendAgain().Count>0 || commlogsKept.GetAll().Count>0) {
					throw new InvalidOperationException("The commlog that was kept was not sent.");
				}
			}),
			new TrialAction("A commlog is given up",ArrangePatient,x => EditCommlog(x,GetNew(x),form => Type(form,"textNote","Asked about the bill"))) { ChangesNothing="the window is closed without Save" },
			new TrialAction("A commlog is saved by itself, and then with Save",ArrangeAutosave,x => EditCommlog(x,GetNew(x),form => {
				Autosave(form,"Asked about the bill");
				Type(form,"textNote","Asked about the bill, will call again");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A commlog is saved by itself, and then given up",ArrangeAutosave,x => EditCommlog(x,GetNew(x),form => {
				Autosave(form,"Asked about the bill");
				x.Kept["commlog"]=Commlogs.Refresh(x.Keys["patient"]).OrderBy(y => y.CommlogNum).Last();
			})) { ChangeBack=PutCommlogBack },
			new TrialAction("A commlog is changed",ArrangeCommlog,x => EditCommlog(x,GetCommlog(x),form => {
				Type(form,"textNote","Asked about the bill, paid it");
				Select(form,"listSentOrReceived",(int)CommSentOrReceived.Received);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A commlog is opened, and saved as it was",ArrangeCommlog,x => EditCommlog(x,GetCommlog(x),form => Press(form,"butSave_Click"))),
			new TrialAction("A signed commlog is changed",x => {
				ArrangeCommlog(x);
				DataCore.NonQ("UPDATE commlog SET Signature='0:SAMPLESIGNATURE' WHERE CommlogNum="+POut.Long(x.Keys["commlog"]));
			},x => EditCommlog(x,GetCommlog(x),form => {
				Type(form,"textNote","Asked about the bill, paid it");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A commlog is deleted",x => {
				ArrangeCommlog(x);
				x.Kept["commlog"]=GetCommlog(x);
			},x => EditCommlog(x,GetCommlog(x),form => Press(form,"butDelete_Click"))) { ChangeBack=PutCommlogBack },
			new TrialAction("The commlog of a received text message cannot be deleted",x => {
				ArrangeCommlog(x);
				DataCore.NonQ("INSERT INTO smsfrommobile (PatNum,ClinicNum,CommlogNum,MsgText,DateTimeReceived,SmsPhoneNumber,MobilePhoneNumber,MsgPart,MsgTotal,MsgRefID,SmsStatus,Flags,IsHidden,"
					+"MatchCount,GuidMessage) VALUES ("+POut.Long(x.Keys["patient"])+","+POut.Long(Rows.CLINIC)+","+POut.Long(x.Keys["commlog"])
					+",'Is Friday free?',CURDATE()-INTERVAL 1 DAY,'5035550100','5035550101',1,1,'',0,'',0,1,'')");
			},x => EditCommlog(x,GetCommlog(x),form => Press(form,"butDelete_Click"))) { ChangesNothing="the window refuses" },
			new TrialAction("A commlog somebody else changed meanwhile is saved",ArrangeCommlog,x => EditCommlog(x,(Commlog)x.Kept["commlog"],form => {
				Type(form,"textNote","Asked about the bill, paid it");
				Press(form,"butSave_Click");
			})) {
				Read=x => x.Kept["commlog"]=GetCommlog(x),
				Between=x => DataCore.NonQ("UPDATE commlog SET Note='Asked about the bill, and the crown',DateTStamp=NOW()+INTERVAL 5 SECOND WHERE CommlogNum="+POut.Long(x.Keys["commlog"])),
			},
			new TrialAction("An old commlog is changed",Start,x => {
				Commlog commlog=Commlogs.GetOne(x.Keys["commlog"]);
				EditCommlog(x,commlog,form => {
					Type(form,"textNote","Changed: "+x.Kind);
					Press(form,"butSave_Click");
				});
			}) { KindsOf="commlog",User=TrialUser.Administrator,RowsLeftOut={ { OF_REFERRAL,"it is a referral source's: 'An old commlog of a referral source is changed'" } } },
			new TrialAction("An old commlog is deleted",x => {
				Start(x);
				x.Kept["commlog"]=GetCommlog(x);
			},x => EditCommlog(x,GetCommlog(x),form => Press(form,"butDelete_Click"))) {
				KindsOf="commlog",User=TrialUser.Administrator,ChangeBack=PutCommlogBack,RowsLeftOut={ { OF_REFERRAL,"it is a referral source's, whose window has no Delete" } },
			},
			#endregion The Commlog window

			#region Referral sources
			new TrialAction("A commlog of a referral source is written",ArrangeReferral,x => EditReferral(x,new Commlog { IsNew=true,CommDateTime=DateTime.Now,
				CommType=CommlogReferralTypes.GetDefaultCommType(),UserNum=Security.CurUser.UserNum,ReferralNum=x.Keys["referral"] },form => {
					Type(form,"textNote","Lunch with the team");
					Press(form,"butSave_Click");
				})),
			new TrialAction("A commlog of a referral source is changed and hidden",ArrangeReferralCommlog,x => EditReferral(x,Commlogs.GetOne(x.Keys["commlog"]),form => {
				Type(form,"textNote","Lunch with the team, in spring");
				Get<WpfControls.UI.CheckBox>(form,"checkHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("An old commlog of a referral source is changed",x => {
				Start(x);
				x.Keys["commlog"]=OF_REFERRAL;
			},x => EditReferral(x,GetCommlog(x),form => {
				Type(form,"textNote","Lunch with the team, in autumn");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A referral source with commlogs is deleted",ArrangeReferralCommlog,x => Referrals.DeleteWithCommlogs(Referrals.GetReferral(x.Keys["referral"]))) {
				User=TrialUser.Administrator,
			},
			#endregion Referral sources

			#region Recall and reactivation
			new TrialAction("A commlog is written for three patients of the recall list",ArrangeThree,x => {
				Commlog commlog=new Commlog { PatNum=x.Keys["patient"],CommDateTime=DateTime.Now,SentOrReceived=CommSentOrReceived.Sent,Mode_=CommItemMode.Phone,
					CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL),UserNum=Security.CurUser.UserNum,Note="Recall  reminder.  Status None",IsNew=true };
				EditCommlog(x,commlog,form => {
					Type(form,"textNote","Recall reminder, by phone");
					Press(form,"butSave_Click");
				});
				CommlogL.TryRecord(new[] { "second patient","third patient" }.Select(y => Commlogs.GetCopyForPatient(commlog,x.Keys[y])).ToList(),CommlogOrigin.Window,
					"The commlog of the first patient is saved, but those of the others are not:");
			}),
			new TrialAction("Recall postcards are printed for three patients",ArrangeThree,x => RecordReminders(x,CommItemTypeAuto.RECALL,PrefC.GetLong(PrefName.RecallStatusMailed))),
			new TrialAction("Reactivation postcards are printed for three patients",ArrangeThree,x => RecordReminders(x,CommItemTypeAuto.REACT,PrefC.GetLong(PrefName.ReactivationStatusMailed))),
			new TrialAction("The recall reminders of a day are undone",x => {
				ArrangeThree(x);
				DateTime dateTime=DateTime.Today.AddDays(-3).AddHours(14);
				foreach(string name in new[] { "patient","second patient" }) {
					CommlogT.CreateCommlog(x.Keys[name],"Recall reminder.  Status None",dateTime,itemMode:CommItemMode.Mail,userNum:Security.CurUser.UserNum,
						commType:Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL));
				}
				CommlogT.CreateCommlog(x.Keys["third patient"],"Asked about the bill",dateTime,itemMode:CommItemMode.Phone,userNum:Security.CurUser.UserNum,
					commType:Commlogs.GetTypeAuto(CommItemTypeAuto.MISC));
			},x => {
				using FormRecallListUndo formRecallListUndo=new FormRecallListUndo();
				x.Windows[nameof(FormRecallListUndo)]=form => {
					Get<OpenPmsDental.UI.ODDatePicker>(form,"odDatePicker").SetDateTime(DateTime.Today.AddDays(-3));
					Press(form,"odDatePicker_DateTextChanged");
					Press(form,"butOK_Click");
				};
				x.Say("Closed with",formRecallListUndo.ShowDialog());
			}) { User=TrialUser.Administrator },
			#endregion Recall and reactivation

			#region Written by another window
			new TrialAction("Confirmation postcards are printed for two patients",ArrangeThree,x => {
				List<Commlog> listCommlogs=new[] { "patient","second patient" }.Select(y => GetOf(x.Keys[y],CommItemTypeAuto.MISC,CommItemMode.Mail,
					"Confirmation postcard printed for "+DateTime.Today.AddDays(7).ToShortDateString())).ToList();
				x.Say("Recorded",CommlogL.TryRecord(listCommlogs,CommlogOrigin.Postcard,NOT_MADE));
			}),
			new TrialAction("A letter is printed",ArrangePatient,x => x.Say("Recorded",CommlogL.TryRecord(
				GetOf(x.Keys["patient"],CommItemTypeAuto.MISC,CommItemMode.Mail,"Letter sent: Welcome. "),CommlogOrigin.Letter,NOT_MADE))),
			new TrialAction("The note of a dropped discount plan is kept",ArrangePatient,x => Commlogs.Insert(
				GetOf(x.Keys["patient"],CommItemTypeAuto.FIN,CommItemMode.None,"Subscriber note from dropped discount plan, saved copy: Pays by card"),CommlogOrigin.DiscountPlan)),
			new TrialAction("A repeating charge that was not made is noted for two patients",ArrangeThree,x => {
				List<Commlog> listCommlogs=new[] { "patient","second patient" }.Select(y => GetOf(x.Keys[y],CommItemTypeAuto.FIN,CommItemMode.None,"The repeating charge was not made")).ToList();
				if(TaskCalls.IsOn()) {//as the tool that makes the charges
					Commlogs.InsertMany(listCommlogs,CommlogOrigin.RepeatingCharge);
					return;
				}
				listCommlogs.ForEach(y => Commlogs.Insert(y));
			}) { User=TrialUser.Administrator,OpenToAnybody=new[] { "createCommlogs" } },
			new TrialAction("The note of a deleted appointment is kept",ArrangePatient,x => {
				Commlog commlog=GetOf(x.Keys["patient"],CommItemTypeAuto.APPT,CommItemMode.None,"Deleted Appt. & saved note: Needs an interpreter");
				commlog.SentOrReceived=CommSentOrReceived.Neither;
				Commlogs.InsertMany(new List<Commlog> { commlog },CommlogOrigin.Appointment);
			}),
			new TrialAction("The commlogs of another program are imported",ArrangePatient,x => x.Say("Recorded",CommlogL.TryRecord(
				GetOf(x.Keys["patient"],CommItemTypeAuto.MISC,CommItemMode.None,"Note of the other program"),CommlogOrigin.Import,NOT_MADE,isTyped:true))),
			new TrialAction("A text message sent by CallFire is noted",ArrangePatient,x => {
				Commlog commlog=GetOf(x.Keys["patient"],CommItemTypeAuto.TEXT,CommItemMode.Text,"5035550101,See you on Friday");
				commlog.DateTimeEnd=DateTime.Now;
				if(!CommlogL.TryRecord(commlog,CommlogOrigin.TextMessage,"The text was sent, but its commlog was not made:") || TaskCalls.IsOn()) {
					return;
				}
				SecurityLogs.MakeLogEntry(EnumPermType.CommlogEdit,commlog.PatNum,"Insert Text Message");
			}),
			#endregion Written by another window
		};

		#region Rows
		private static void ArrangePatient(TrialContext trialContext) {
			Start(trialContext);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangeThree(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["second patient"]=Rows.NewPatient("Example","Robin").PatNum;
			trialContext.Keys["third patient"]=Rows.NewPatient("Example","Kim").PatNum;
		}

		private static void ArrangeAutosave(TrialContext trialContext) {
			ArrangePatient(trialContext);
			PrefT.UpdateBool(PrefName.CommLogAutoSave,true);
		}

		private static void ArrangeCommlog(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["commlog"]=CommlogT.CreateCommlog(trialContext.Keys["patient"],"Asked about the bill",DateTime.Today.AddDays(-1).AddHours(9),
				itemMode:CommItemMode.Phone,userNum:Security.CurUser.UserNum,commType:Commlogs.GetTypeAuto(CommItemTypeAuto.MISC)).CommlogNum;
		}

		private static void ArrangeReferral(TrialContext trialContext) {
			Start(trialContext);
			trialContext.Keys["referral"]=ReferralT.CreateReferralWithoutRefAttach(0,fName:"Alex",lName:"Example").ReferralNum;
		}

		private static void ArrangeReferralCommlog(TrialContext trialContext) {
			ArrangeReferral(trialContext);
			Commlog commlog=CommlogT.CreateCommlogReferral(trialContext.Keys["referral"],"Lunch with the team",CommItemMode.InPerson,CommSentOrReceived.Sent,Security.CurUser.UserNum);
			trialContext.Keys["commlog"]=commlog.CommlogNum;
		}

		///<summary>Nobody finds a deleted entry any more, whoever asks.</summary>
		private static void PutCommlogBack(TrialContext trialContext) {
			OpenPmsDentalBusiness.Crud.CommlogCrud.Insert((Commlog)trialContext.Kept["commlog"],true);
		}

		private static Commlog GetCommlog(TrialContext trialContext) {
			return Commlogs.GetOne(trialContext.Keys["commlog"]);
		}

		///<summary>As the Commlog button starts it, at a fixed time of the day: it is part of what a signature signs.</summary>
		private static Commlog GetNew(TrialContext trialContext) {
			return new Commlog { PatNum=trialContext.Keys["patient"],CommDateTime=DateTime.Today.AddHours(9),CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC),
				Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Received,UserNum=Security.CurUser.UserNum,IsNew=true };
		}

		private static Commlog GetOf(long patNum,CommItemTypeAuto commItemTypeAuto,CommItemMode commItemMode,string note) {
			return new Commlog { PatNum=patNum,CommDateTime=DateTime.Now,CommType=Commlogs.GetTypeAuto(commItemTypeAuto),Mode_=commItemMode,SentOrReceived=CommSentOrReceived.Sent,Note=note,
				UserNum=Security.CurUser.UserNum };
		}
		#endregion Rows

		#region Clicks
		private static void EditCommlog(TrialContext trialContext,Commlog commlog,Action<Form> action) {
			trialContext.Windows[nameof(FrmCommItem)]=action;
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.ShowDialog();
			trialContext.Say("Saved",frmCommItem.IsDialogOK);
		}

		private static void EditReferral(TrialContext trialContext,Commlog commlog,Action<Form> action) {
			trialContext.Windows[nameof(FrmCommReferral)]=action;
			FrmCommReferral frmCommReferral=new FrmCommReferral { CommlogCur=commlog };
			frmCommReferral.ShowDialog();
			trialContext.Say("Saved",frmCommReferral.IsDialogOK);
		}

		private static void Select(object window,string listBox,int index) {
			Get<WpfControls.UI.ListBox>(window,listBox).SetSelected(index);
		}

		private static void Sign(object window) {
			OpenPmsDental.UI.SignatureBoxWrapper signatureBoxWrapper=Get<WpfControls.UI.SignatureBoxWrapper>(window,"signatureBoxWrapper").signatureBoxWrapper;
			Press(signatureBoxWrapper,"ClearSignature",false);//as the first touch of the pen does
			Get<OpenPmsDental.UI.SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(20,30),new PointF(60,12),new PointF(100,34),new PointF(140,15) });
			Press(window,"signatureBoxWrapper_SignatureChanged");
		}

		///<summary>What the window's timer does ten seconds after something was typed.</summary>
		private static void Autosave(object window,string note) {
			Type(window,"textNote",note);
			Press(window,"timerAutoSave_Tick");
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(Get<bool>(window,"_isAutosaveRunning") && DateTime.Now<dateTimeEnd) {
				Settle();
			}
		}

		///<summary>What the recall list does for the patients whose postcards were printed.</summary>
		private static void RecordReminders(TrialContext trialContext,CommItemTypeAuto commItemTypeAuto,long defNumStatus) {
			long[] arrayPatNums=new[] { trialContext.Keys["patient"],trialContext.Keys["second patient"],trialContext.Keys["third patient"] };
			if(TaskCalls.IsOn()) {
				Commlogs.InsertForRecallsOrReactivations(arrayPatNums.Select((x,i) => (x,i)).ToList(),CommItemMode.Mail,defNumStatus,commItemTypeAuto);
				return;
			}
			for(int i=0;i<arrayPatNums.Length;i++) {
				Commlogs.InsertForRecallOrReactivation(arrayPatNums[i],CommItemMode.Mail,i,defNumStatus,commItemTypeAuto);
			}
		}
		#endregion Clicks
	}
}
