// Bugs of the lists (docs/port-notes/READS-RECALLS.md, part 7): the Reactivation list selects the rows staff chose and lists everybody without a limit;
// the Recall list and its letters count reminders alike; the ASAP list shows the carrier;
// the e-mail inbox takes an empty date box as no limit, reads again what was deleted, and writes numbers into the Audit Trail; a program alert is marked
// as read once. The windows are built in memory. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Recall=OpenPmsDentalBusiness.Recall;

namespace BPROCTests {
	[TestClass]
	public class ListBugsDbTests {
		private const string MAILBOX="frontdesk@example.com";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//what the test saves goes to this database, as the API would save it
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		#region Helpers
		private static void WithPrefs(Action action,params (PrefName PrefName,string Value)[] arrayPrefs) {
			List<(PrefName PrefName,string Value)> listWas=arrayPrefs.Select(x => (x.PrefName,PrefC.GetString(x.PrefName))).ToList();
			try {
				foreach((PrefName prefName,string value) in arrayPrefs) {
					Prefs.UpdateString(prefName,value);
				}
				action();
			}
			finally {
				foreach((PrefName prefName,string value) in listWas) {
					Prefs.UpdateString(prefName,value);
				}
			}
		}

		///<summary>Does what the test says in the window, and gives the texts of the message boxes. A question is answered with OK, any other window is closed.</summary>
		private static List<string> InWindow<T>(Func<T> funcMake,string methodLoad,Action<T> action) where T : Form {
			return WindowRig.Run(() => {
				using T form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,methodLoad);
				action(form);
			},form => {
				System.Windows.Forms.Button? button=form.Controls.Find("butOK",true).OfType<System.Windows.Forms.Button>().FirstOrDefault();
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
		}
		#endregion Helpers

		#region Reactivation list
		///<summary>A patient last seen some years ago, who belongs on the list.</summary>
		private static Patient NewPatientToReactivate() {
			Patient patient=PatientT.CreatePatient(suffix:"React",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today.AddYears(-3),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			return patient;
		}

		///<summary>The commlog type Reactivation, which the list needs.</summary>
		private static long GetReactivationCommType() {
			string value=CommItemTypeAuto.REACT.GetDescription(true);
			if(!Defs.GetDefsForCategory(DefCat.CommLogTypes,true).Any(x => x.ItemValue==value)) {
				DefT.CreateDefinition(DefCat.CommLogTypes,"Reactivation",value);
				Cache.Refresh(InvalidType.Defs);
			}
			return Commlogs.GetTypeAuto(CommItemTypeAuto.REACT);
		}

		///<summary>An empty box in Reactivation Setup is kept as -1 and means no limit. The list asked for fewer than -1 contacts, and so left out everybody ever contacted.</summary>
		[TestMethod]
		public void ReactivationList_WithoutALimit_ListsThoseContactedBefore() {
			long commType=GetReactivationCommType();
			Patient patientNever=NewPatientToReactivate();
			Patient patientTwice=NewPatientToReactivate();
			for(int i=1;i<=2;i++) {
				OpenPmsDentalBusiness.Crud.CommlogCrud.Insert(new Commlog { PatNum=patientTwice.PatNum,CommDateTime=DateTime.Today.AddDays(-30*i),CommType=commType,Note="Called" });
			}
			string Listed(int countContactMax) {
				List<long> listPatNums=new List<long>();
				WithPrefs(() => {
					DataTable table=Reactivations.GetReactivationList(DateTime.MaxValue,DateTime.MinValue,false,false,false,0,new List<long>(),0,0,ReactivationListSort.LastSeen,RecallListShowNumberReminders.All);
					listPatNums=table.Rows.Cast<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).ToList();
				},(PrefName.ReactivationContactInterval,"-1"),(PrefName.ReactivationCountContactMax,countContactMax.ToString()));
				return (listPatNums.Contains(patientNever.PatNum) ? "never " : "")+(listPatNums.Contains(patientTwice.PatNum) ? "twice" : "");
			}
			Assert.AreEqual("never twice",Listed(-1));
			Assert.AreEqual("never twice",Listed(3));
			Assert.AreEqual("never ",Listed(2));
			Assert.AreEqual("never ",Listed(0));
		}
		#endregion Reactivation list

		#region Recall and ASAP lists
		private static Recall NewRecall(Patient patient,DateTime datePrevious=new DateTime(),RecallPriority recallPriority=RecallPriority.Normal) {
			return RecallT.CreateRecall(patient.PatNum,RecallTypes.GetDeepCopy().First().RecallTypeNum,DateTime.Today,new Interval(0,0,6,0),datePrevious:datePrevious,priority:recallPriority);
		}

		///<summary>Reminders by two ways on one day are two. The list counted every entry, the letters the days and the ways, both also an entry of the day of the previous recall as
		///well: which letter went out was not the one that the list's number promised.</summary>
		[TestMethod]
		public void RecallReminders_CountOnceForEachDayAndSource_InTheListAndForTheLetters() {
			Patient patient=PatientT.CreatePatient(suffix:"Recall",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			DateTime datePrevious=DateTime.Today.AddDays(-200);
			Recall recall=NewRecall(patient,datePrevious);
			void AddReminder(DateTime dateTime,CommItemSource commItemSource) {
				OpenPmsDentalBusiness.Crud.CommlogCrud.Insert(new Commlog { PatNum=patient.PatNum,CommDateTime=dateTime,CommSource=commItemSource,Note="Reminder",
					CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL) });
			}
			AddReminder(datePrevious.AddHours(10),CommItemSource.User);//with the visit itself: before this recall
			AddReminder(DateTime.Today.AddDays(-100).AddHours(9),CommItemSource.ProgramLink);
			AddReminder(DateTime.Today.AddDays(-100).AddHours(10),CommItemSource.ProgramLink);//the same way on the same day
			AddReminder(DateTime.Today.AddDays(-100).AddHours(11),CommItemSource.User);
			string CountInList(RecallListShowNumberReminders showNumberReminders) {
				DataTable table=Recalls.GetRecallList(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(1),false,0,new List<long>(),0,RecallListSort.DueDate,showNumberReminders,-1,doShowReminded:true);
				return string.Join(",",table.Rows.OfType<DataRow>().Where(x => x["RecallNum"].ToString()==recall.RecallNum.ToString()).Select(x => x["numberOfReminders"].ToString()));
			}
			string listAll="",listOne="",listTwo="";
			WithPrefs(() => {
				listAll=CountInList(RecallListShowNumberReminders.All);
				listOne=CountInList(RecallListShowNumberReminders.One);
				listTwo=CountInList(RecallListShowNumberReminders.Two);
			},(PrefName.RecallTypesShowingInList,""));
			string countInLetters=Recalls.GetAddrTable(new List<long> { recall.RecallNum },false).Rows[0]["numberOfReminders"].ToString()!;
			Assert.AreEqual("list 2, letters 2","list "+listAll+", letters "+countInLetters);
			Assert.AreEqual("",listOne);
			Assert.AreEqual("2",listTwo);
		}

		///<summary>The recalls of the ASAP list had no cell for the column Carrier Name: it stayed empty, and the columns after it moved one to the left.</summary>
		[TestMethod]
		public void AsapList_ShowsTheCarrier_AndNoColumnMoves() {
			Patient patient=PatientT.CreatePatient(suffix:"Asap",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample Dental").CarrierNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum);
			Recall recall=NewRecall(patient,recallPriority:RecallPriority.ASAP);
			recall.Note="Mornings only";
			OpenPmsDentalBusiness.Crud.RecallCrud.Update(recall);
			List<DisplayField> listDisplayFieldsWas=DisplayFields.GetForCategory(DisplayFieldCategory.RecallList);
			void SaveColumns(List<DisplayField> listDisplayFields) {
				DisplayFields.SaveListForCategory(listDisplayFields,DisplayFieldCategory.RecallList,DisplayFields.GetForCategory(DisplayFieldCategory.RecallList));
				Cache.Refresh(InvalidType.DisplayFields);
			}
			SaveColumns(new List<DisplayField> { new DisplayField("Patient",120,DisplayFieldCategory.RecallList),
				new DisplayField("Carrier Name",100,DisplayFieldCategory.RecallList),new DisplayField("Note",214,DisplayFieldCategory.RecallList) });
			try {
				InWindow(() => new FormASAP(),"FormASAP_Load",formASAP => {
					WindowRig.Call(formASAP,"FillGridRecalls");
					GridOD gridRecalls=WindowRig.Get<GridOD>(formASAP,"gridRecalls");
					GridRow gridRow=gridRecalls.ListGridRows.Single(x => ((Recall)x.Tag).RecallNum==recall.RecallNum);
					Assert.AreEqual(patient.LName+", "+patient.FName+"|Sample Dental|Mornings only",string.Join("|",gridRow.Cells.Select(x => x.Text)));
				});
			}
			finally {
				SaveColumns(listDisplayFieldsWas);
			}
		}
		#endregion Recall and ASAP lists

		#region E-mail inbox
		private static long AddMessage(string subject,int daysAgo,EmailSentOrReceived emailSentOrReceived,long patNumSubj=0) {
			bool isSent=EmailMessages.IsSent(emailSentOrReceived);
			return OpenPmsDentalBusiness.Crud.EmailMessageCrud.Insert(new EmailMessage { FromAddress=isSent ? MAILBOX : "sample@example.com",ToAddress=isSent ? "sample@example.com" : MAILBOX,
				RecipientAddress=isSent ? "" : MAILBOX,CcAddress="",BccAddress="",Subject=subject,BodyText="The words of the message",RawEmailIn="",
				MsgDateTime=DateTime.Today.AddDays(-daysAgo).AddHours(9),SentOrReceived=emailSentOrReceived,PatNumSubj=patNumSubj,MsgType=EmailMessageSource.Manual });
		}

		///<summary>One mailbox with a new and an old message in each box: the window opens with the last 31 days.</summary>
		private static List<string> InInbox(Action<FormEmailInbox> action) {
			DataCore.NonQ("DELETE FROM emailmessage");
			DataCore.NonQ("DELETE FROM emailaddress");
			EmailAddressT.CreateEmailAddress(MAILBOX,MAILBOX);
			Cache.Refresh(InvalidType.Email);
			AddMessage("New in",1,EmailSentOrReceived.Read);
			AddMessage("Old in",200,EmailSentOrReceived.Read);
			AddMessage("New out",1,EmailSentOrReceived.Sent);
			AddMessage("Old out",200,EmailSentOrReceived.Sent);
			return InWindow(() => new FormEmailInbox(),"FormEmailInbox_Load",action);
		}

		private static string Shown(FormEmailInbox formEmailInbox,string grid) {
			return string.Join("|",WindowRig.Get<GridOD>(formEmailInbox,grid).ListGridRows.Select(x => ((EmailMessage)x.Tag).Subject));
		}

		private static void ChooseBox(FormEmailInbox formEmailInbox,int index) {
			WindowRig.Get<OpenPmsDental.UI.TabControl>(formEmailInbox,"tabControl").SelectedIndex=index;
			WindowRig.Call(formEmailInbox,"tabControl_SelectedIndexChanged");
		}

		private static void Type(FormEmailInbox formEmailInbox,string name,string text) {
			WindowRig.Get<Control>(formEmailInbox,name).Text=text;
		}

		[TestMethod]
		public void Mailbox_WithoutADate_HasNoLimitOnThatSide() {
			InInbox(formEmailInbox => { });
			EmailAddress emailAddress=EmailAddresses.GetDeepCopy().Single();
			string Get(DateTime dateFrom,DateTime dateTo) {
				return string.Join("|",EmailMessages.GetMailboxForAddress(emailAddress,dateFrom,dateTo,MailboxType.Inbox,MailboxType.Sent).Select(x => x.Subject).OrderBy(x => x));
			}
			Assert.AreEqual("New in|New out|Old in|Old out",Get(DateTime.MinValue,DateTime.MinValue));
			Assert.AreEqual("New in|New out",Get(DateTime.Today.AddDays(-31),DateTime.MinValue));
			Assert.AreEqual("Old in|Old out",Get(DateTime.MinValue,DateTime.Today.AddDays(-31)));
			Assert.AreEqual("New in|New out",Get(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(-1)),"Both days count whole.");
			Assert.AreEqual("",Get(DateTime.Today.AddDays(-100),DateTime.Today.AddDays(-50)));
		}

		///<summary>Clear empties the date boxes. The next refresh, also one that comes by itself, then asked for messages of the year 1.</summary>
		[TestMethod]
		public void Inbox_Clear_LeavesTheDatesEmpty_AndShowsAll() {
			InInbox(formEmailInbox => {
				Assert.AreEqual("New in",Shown(formEmailInbox,"gridInbox"));
				Assert.AreEqual("New out",Shown(formEmailInbox,"gridSent"));
				WindowRig.Call(formEmailInbox,"butClear_Click");
				Assert.AreEqual("",WindowRig.Get<Control>(formEmailInbox,"textDateFrom").Text+WindowRig.Get<Control>(formEmailInbox,"textDateTo").Text);
				Assert.AreEqual("New in|Old in",Shown(formEmailInbox,"gridInbox"));
				WindowRig.Call(formEmailInbox,"RefreshForEvent");
				Assert.AreEqual("New in|Old in",Shown(formEmailInbox,"gridInbox"),"After new mail.");
				ChooseBox(formEmailInbox,1);
				Assert.AreEqual("New out|Old out",Shown(formEmailInbox,"gridSent"));
			});
		}

		///<summary>A search without words looked only through the messages that were loaded, whatever dates were typed.</summary>
		[TestMethod]
		public void Inbox_ASearchWithoutWords_LooksThroughTheDatesTyped() {
			InInbox(formEmailInbox => {
				Type(formEmailInbox,"textSearchEmail","sample@");
				Type(formEmailInbox,"textDateFrom",DateTime.Today.AddDays(-300).ToShortDateString());
				Type(formEmailInbox,"textDateTo",DateTime.Today.AddDays(-100).ToShortDateString());
				WindowRig.Call(formEmailInbox,"butSearch_Click");
				Assert.AreEqual("Old in",Shown(formEmailInbox,"gridInbox"));
				Assert.AreEqual("Old out",Shown(formEmailInbox,"gridSent"));
				Type(formEmailInbox,"textDateFrom","");
				Type(formEmailInbox,"textDateTo","");
				WindowRig.Call(formEmailInbox,"butSearch_Click");
				Assert.AreEqual("New in|Old in",Shown(formEmailInbox,"gridInbox"));
			});
		}

		///<summary>The program said that the message is gone, and went on showing it: only the Sent box was read again.</summary>
		[TestMethod]
		public void Inbox_AMessageDeletedElsewhere_GoesFromTheList() {
			List<string> listMessages=InInbox(formEmailInbox => {
				DataCore.NonQ("DELETE FROM emailmessage WHERE Subject='New in'");
				GridOD gridInbox=WindowRig.Get<GridOD>(formEmailInbox,"gridInbox");
				gridInbox.SetSelected(0,true);
				WindowRig.CallWith(formEmailInbox,"gridInboxSent_CellClick",new ODGridClickEventArgs(0,0,MouseButtons.Left));
				Assert.AreEqual("",Shown(formEmailInbox,"gridInbox"));
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Email has been deleted.")),string.Join(" | ",listMessages));
		}

		///<summary>What must be read again is remembered until it is: a reply sent from the inbox shows as soon as Sent is chosen.</summary>
		[TestMethod]
		public void Inbox_ABoxToBeReadAgain_IsReadWhenItIsChosen() {
			InInbox(formEmailInbox => {
				AddMessage("Reply",0,EmailSentOrReceived.Sent);
				typeof(FormEmailInbox).GetMethod("FillInboxOrSent",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formEmailInbox,new object[] { true });//as when the message window closes
				ChooseBox(formEmailInbox,1);
				Assert.AreEqual("Reply|New out",Shown(formEmailInbox,"gridSent"));
			});
		}

		///<summary>The line of a deleted web mail held both addresses, the subject and the first words.</summary>
		[TestMethod]
		public void WebMail_Deleted_TheAuditTrailHasNumbersOnly() {
			Patient patient=PatientT.CreatePatient(suffix:"Mail",lName:"Sample",fName:"Jane");
			long emailMessageNum=0;
			string shownAfter="";
			List<string> listMessages=InInbox(formEmailInbox => {
				emailMessageNum=AddMessage("Private subject",2,EmailSentOrReceived.WebMailSent,patient.PatNum);
				ChooseBox(formEmailInbox,1);
				WindowRig.Set(formEmailInbox,"_isRefreshSent",true);
				WindowRig.Call(formEmailInbox,"FillGridSent");
				GridOD gridSent=WindowRig.Get<GridOD>(formEmailInbox,"gridSent");
				gridSent.SetAll(false);
				gridSent.SetSelected(gridSent.ListGridRows.FindIndex(x => ((EmailMessage)x.Tag).EmailMessageNum==emailMessageNum),true);
				WindowRig.Call(formEmailInbox,"butDelete_Click");
				shownAfter=Shown(formEmailInbox,"gridSent");
			});
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM emailmessage WHERE EmailMessageNum="+POut.Long(emailMessageNum)),string.Join(" | ",listMessages));
			string where=" FROM securitylog WHERE PermType="+(int)EnumPermType.WebMailDelete+" ORDER BY SecurityLogNum DESC LIMIT 1";
			Assert.AreEqual("Webmail deleted. Message #"+emailMessageNum+", "+DateTime.Today.AddDays(-2).ToShortDateString()+", patient #"+patient.PatNum+".",DataCore.GetScalar("SELECT LogText"+where));
			Assert.AreEqual(emailMessageNum.ToString(),DataCore.GetScalar("SELECT FKey"+where));
			Assert.AreEqual("New out",shownAfter);
		}

		///<summary>What the OpenPMS API enters with its save, the program doesn't enter once more.</summary>
		[TestMethod]
		public void WhatTheApiSaves_HasNoLineOfTheProgramBesideIt() {
			Patient patient=PatientT.CreatePatient(suffix:"Once",lName:"Sample",fName:"Jane");
			void Log() {
				RxPats.LogCreated(patient.PatNum);
				EmailMessages.LogWebMailDeleted(new EmailMessage { EmailMessageNum=901,PatNum=patient.PatNum,MsgDateTime=new DateTime(2026,3,2) });
			}
			string Count() => DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+POut.Long(patient.PatNum)+" AND PermType IN ("+(int)EnumPermType.RxCreate+","+(int)EnumPermType.WebMailDelete+")");
			Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? funcWas=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride;
			try {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => true;
				Log();
				Assert.AreEqual("0",Count());
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
				Log();
				Assert.AreEqual("2",Count());
			}
			finally {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=funcWas;
			}
		}
		#endregion E-mail inbox

		#region Statements
		///<summary>Many statements changed at once: the end dates were saved by the question whether the start dates are alike. A note for statements with one start and
		///different ends took all their ends away, and an end typed for statements with different starts was lost.</summary>
		[TestMethod]
		public void ManyStatements_KeepTheirEndDates_AndTakeTheOneTyped() {
			Patient patient=PatientT.CreatePatient(suffix:"StmtEnds");
			DateTime today=DateTime.Today;
			Statement NewStatement(int daysStart,int daysEnd) {
				Statement statement=new Statement { PatNum=patient.PatNum,Mode_=StatementMode.Mail,DateSent=today,DateRangeFrom=today.AddDays(-daysStart),
					DateRangeTo=today.AddDays(-daysEnd) };
				Statements.Insert(statement);
				return statement;
			}
			string SaveAndGetDates(string textBox,string text,params Statement[] arrayStatements) {
				List<long> listStatementNums=arrayStatements.Select(x => x.StatementNum).ToList();
				List<string> listMessages=InWindow(() => new FormStatementOptions(true) { ListStatements=Statements.GetStatements(listStatementNums) },"FormStatementOptions_Load",
					formStatementOptions => {
						WindowRig.Get<Control>(formStatementOptions,textBox).Text=text;
						WindowRig.Call(formStatementOptions,"SaveToDb");
					});
				Assert.AreEqual("",string.Join(" | ",listMessages));
				return string.Join(" ",Statements.GetStatements(listStatementNums).OrderBy(x => x.StatementNum)
					.Select(x => (today-x.DateRangeFrom).Days+"-"+(today-x.DateRangeTo).Days+x.Note));
			}
			Assert.AreEqual("60-30Hello 60-10Hello",SaveAndGetDates("textNote","Hello",NewStatement(60,30),NewStatement(60,10)));
			Assert.AreEqual("60-5 40-5",SaveAndGetDates("textDateEnd",today.AddDays(-5).ToShortDateString(),NewStatement(60,30),NewStatement(40,10)));
		}
		#endregion Statements

		#region Alerts
		///<summary>Of equal alerts shown as one, those already read got a second mark, when the program marks them itself.</summary>
		[TestMethod]
		public void Alerts_AreMarkedAsReadOnce() {
			const long userNum=987654;
			AlertReads.Insert(new AlertRead(51,userNum));
			AlertReads.MarkRead(userNum,new List<long> { 51,52 });
			AlertReads.MarkRead(userNum,new List<long> { 51,52,52 });
			AlertReads.MarkRead(userNum,new List<long>());
			Assert.AreEqual("51,52",DataCore.GetScalar("SELECT GROUP_CONCAT(AlertItemNum ORDER BY AlertItemNum) FROM alertread WHERE UserNum="+POut.Long(userNum)));
		}
		#endregion Alerts
	}
}
