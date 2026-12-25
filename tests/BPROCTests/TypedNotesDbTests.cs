// Card numbers typed into commlogs, tasks, appointment notes and the family's financial note are masked when they are saved (docs/specs/api-ledger.md, section 9, number 80; owner, 2026-12-24),
// by the program's own saves on a scratch database: new and changed texts, a copy, a text that nobody changed, a sent text, and the numbers of the patient's plans, which stay.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;
using Task=OpenPmsDentalBusiness.Task;

namespace BPROCTests {
	[TestClass]
	public class TypedNotesDbTests {
		private const string TYPED=TypedNoteCases.Typed;
		private const string STORED=TypedNoteCases.Stored;
		private Patient _patient=null!;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Typed notes").CarrierNum,groupNum:"70");
			PatPlanT.CreatePatPlan(1,_patient.PatNum,InsSubT.CreateInsSub(_patient.PatNum,insPlan.PlanNum,TypedNoteCases.MemberId).InsSubNum);
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		///<summary>As an earlier version stored it.</summary>
		private static void StoreAsTyped(string table,string column,string columnKey,long key) {
			DataCore.NonQ("UPDATE "+table+" SET "+column+"='"+POut.String(TYPED)+"' WHERE "+columnKey+"="+POut.Long(key));
		}

		#region Commlogs
		private Commlog NewCommlog(string note) {
			return new Commlog { PatNum=_patient.PatNum,CommDateTime=DateTime.Now,Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Received,Note=note,Signature="" };
		}

		[TestMethod]
		public void Commlog_NewAndChanged_IsMasked_AnUnchangedOneAndASentTextAreNot() {
			foreach(CommlogOrigin commlogOrigin in Enum.GetValues<CommlogOrigin>()) {
				Commlog commlogNew=NewCommlog(TYPED);
				Commlogs.Insert(commlogNew,commlogOrigin);
				string expected=commlogOrigin==CommlogOrigin.TextMessage ? TYPED : STORED;
				Assert.AreEqual(expected,Commlogs.GetOne(commlogNew.CommlogNum).Note,commlogOrigin.ToString());
				Assert.AreEqual(expected,commlogNew.Note,"The window has what is stored.");
			}
			Commlog commlog=NewCommlog("Called");
			Commlogs.InsertMany(new List<Commlog> { commlog },CommlogOrigin.Appointment);
			StoreAsTyped("commlog","Note","CommlogNum",commlog.CommlogNum);
			Commlog commlogOld=Commlogs.GetOne(commlog.CommlogNum);
			Commlog commlogChanged=commlogOld.Copy();
			commlogChanged.Mode_=CommItemMode.Email;
			Commlogs.Update(commlogChanged);
			commlogChanged.SentOrReceived=CommSentOrReceived.Sent;
			Commlogs.Update(commlogChanged,commlogOld);
			Assert.AreEqual(TYPED,Commlogs.GetOne(commlog.CommlogNum).Note,"Nobody changed the text.");
			commlogChanged.Note=TYPED+", again";
			Commlogs.Update(commlogChanged,commlogOld);
			Assert.AreEqual(STORED+", again",Commlogs.GetOne(commlog.CommlogNum).Note);
			StoreAsTyped("commlog","Note","CommlogNum",commlog.CommlogNum);
			commlogChanged.Note=TYPED+", later";
			Commlogs.Update(commlogChanged);
			Assert.AreEqual(STORED+", later",Commlogs.GetOne(commlog.CommlogNum).Note);
		}
		#endregion Commlogs

		#region Tasks
		private static Task NewTask(string descript,TaskObjectType taskObjectType,long keyNum) {
			Task task=new Task { Descript=descript,DescriptOverride=descript,UserNum=Security.CurUser.UserNum,DateTimeEntry=DateTime.Now,ObjectType=taskObjectType,KeyNum=keyNum };
			Tasks.Insert(task);
			return Tasks.GetOne(task.TaskNum);
		}

		private static string Texts(TaskAttachment taskAttachment) {
			TaskAttachment taskAttachmentStored=TaskAttachments.GetOne(taskAttachment.TaskAttachmentNum);
			return taskAttachmentStored.Description+"|"+taskAttachmentStored.TextValue;
		}

		[TestMethod]
		public void Task_ItsTexts_AreMasked_AndACopyIsANewText() {
			Task task=NewTask(TYPED,TaskObjectType.Patient,_patient.PatNum);
			Assert.AreEqual(STORED+"|"+STORED,task.Descript+"|"+task.DescriptOverride);
			Assert.AreEqual(TypedNoteCases.StoredWithoutPlan,NewTask(TYPED,TaskObjectType.None,0).Descript,"A task about nobody has no plan.");
			Appointment appointment=AppointmentT.CreateAppointment(_patient.PatNum,DateTime.Today.AddDays(3).AddHours(9),0,_patient.PriProv);
			Assert.AreEqual(STORED,NewTask(TYPED,TaskObjectType.Appointment,appointment.AptNum).Descript);
			StoreAsTyped("task","Descript","TaskNum",task.TaskNum);
			Task taskOld=Tasks.GetOne(task.TaskNum);
			task=taskOld.Copy();
			task.TaskStatus=TaskStatusEnum.Viewed;
			Tasks.Update(task,taskOld);
			Assert.AreEqual(TYPED,Tasks.GetOne(task.TaskNum).Descript,"Nobody changed the text.");
			Task taskCopy=taskOld.Copy();
			Tasks.Insert(taskCopy);
			Assert.AreEqual(STORED,Tasks.GetOne(taskCopy.TaskNum).Descript);
			taskOld=task.Copy();
			task.Descript=TYPED+", again";
			Tasks.Update(task,taskOld);
			Assert.AreEqual(STORED+", again",Tasks.GetOne(task.TaskNum).Descript);
		}

		[TestMethod]
		public void Task_ItsNotesAndItsAttachments_AreMasked() {
			Task task=NewTask("Call the lab",TaskObjectType.Patient,_patient.PatNum);
			TaskNote taskNote=new TaskNote { TaskNum=task.TaskNum,UserNum=Security.CurUser.UserNum,Note=TYPED };
			TaskNotes.Insert(taskNote);
			string commandNote="SELECT Note FROM tasknote WHERE TaskNoteNum="+taskNote.TaskNoteNum;
			Assert.AreEqual(STORED,Scalar(commandNote));
			StoreAsTyped("tasknote","Note","TaskNoteNum",taskNote.TaskNoteNum);
			taskNote.Note=TYPED;
			taskNote.DateTimeNote=DateTime.Today;
			TaskNotes.Update(taskNote);
			Assert.AreEqual(TYPED,Scalar(commandNote),"Its date alone.");
			taskNote.Note=TYPED+", again";
			TaskNotes.Update(taskNote);
			Assert.AreEqual(STORED+", again",Scalar(commandNote));
			TaskAttachment taskAttachment=new TaskAttachment { TaskNum=task.TaskNum,Description=TYPED,TextValue=TYPED };
			TaskAttachments.Insert(taskAttachment);
			Assert.AreEqual(STORED+"|"+STORED,Texts(taskAttachment));
			StoreAsTyped("taskattachment","TextValue","TaskAttachmentNum",taskAttachment.TaskAttachmentNum);
			taskAttachment.Description="Card "+TYPED;
			taskAttachment.TextValue=TYPED;
			TaskAttachments.Update(taskAttachment);
			Assert.AreEqual("Card "+STORED+"|"+TYPED,Texts(taskAttachment));
			TaskAttachment taskAttachmentOld=TaskAttachments.GetOne(taskAttachment.TaskAttachmentNum);
			taskAttachment.TextValue="Card "+TYPED;
			TaskAttachments.Update(taskAttachment,taskAttachmentOld);
			Assert.AreEqual("Card "+STORED+"|Card "+STORED,Texts(taskAttachment));
		}
		#endregion Tasks

		#region Appointments
		private static string NoteOf(Appointment appointment) {
			return Appointments.GetOneApt(appointment.AptNum).Note;
		}

		[TestMethod]
		public void Appointment_EachWayOfSaving_MasksItsNote() {
			Appointment appointment=AppointmentT.CreateAppointment(_patient.PatNum,DateTime.Today.AddDays(3).AddHours(9),0,_patient.PriProv,aptNote:TYPED);
			Assert.AreEqual(STORED,NoteOf(appointment));
			StoreAsTyped("appointment","Note","AptNum",appointment.AptNum);
			Appointment appointmentOld=Appointments.GetOneApt(appointment.AptNum);
			Appointment appointmentNew=appointmentOld.Copy();
			appointmentNew.IsHygiene=true;
			Appointments.Update(appointmentNew,appointmentOld);
			Assert.AreEqual(TYPED,NoteOf(appointment),"Nobody changed the text.");
			appointmentOld=appointmentNew.Copy();
			appointmentNew.Note=TYPED+", again";
			Appointments.Update(appointmentNew,appointmentOld);
			Assert.AreEqual(STORED+", again",NoteOf(appointment));
			appointmentOld=appointmentNew.Copy();
			appointmentNew.Note=TYPED+", in the list";
			Appointments.Sync(new List<Appointment> { appointmentNew },new List<Appointment> { appointmentOld },_patient.PatNum);
			Assert.AreEqual(STORED+", in the list",NoteOf(appointment));
			StoreAsTyped("appointment","Note","AptNum",appointment.AptNum);
			Appointment appointmentCopy=Appointments.GetOneApt(appointment.AptNum);
			Appointments.Insert(appointmentCopy);
			Assert.AreEqual(STORED,NoteOf(appointmentCopy),"A visit made from another's note is a new text.");
		}
		#endregion Appointments

		#region The family
		[TestMethod]
		public void FamilysFinancialNote_IsMasked_AndEveryMembersPlanCounts() {
			Patient patientChild=PatientT.CreatePatient(lName:"Sample",fName:"Sam",guarantor:_patient.PatNum);
			PatientNote patientNoteOld=PatientNotes.Refresh(patientChild.PatNum,_patient.PatNum);
			PatientNote patientNote=patientNoteOld.Copy();
			patientNote.FamFinancial=TYPED;
			PatientNotes.Update(patientNote,patientNoteOld,_patient.PatNum);
			Assert.AreEqual(STORED,PatientNotes.Refresh(_patient.PatNum,_patient.PatNum).FamFinancial);
			StoreAsTyped("patientnote","FamFinancial","PatNum",_patient.PatNum);
			patientNoteOld=PatientNotes.Refresh(patientChild.PatNum,_patient.PatNum);
			patientNote=patientNoteOld.Copy();
			patientNote.Service="Recall in May";
			PatientNotes.Update(patientNote,patientNoteOld,_patient.PatNum);
			Assert.AreEqual(TYPED,PatientNotes.Refresh(_patient.PatNum,_patient.PatNum).FamFinancial,"Nobody changed the text.");
			Assert.AreEqual(STORED,TypedNotes.OfFamily(TYPED,null,patientChild.PatNum));
			Assert.AreEqual(TypedNoteCases.StoredWithoutPlan,TypedNotes.OfCommlog(TYPED,null,patientChild.PatNum),"Of a note about the child only the child's plans count.");
			CollectionAssert.AreEquivalent(new[] { TypedNoteCases.MemberId,"70" },InsSubs.GetNumbersOfPlans(_patient.PatNum,isFamily:false));
			Assert.AreEqual(0,InsSubs.GetNumbersOfPlans(patientChild.PatNum,isFamily:false).Count);
		}
		#endregion The family

		#region Accounting
		///<summary>Fictional numbers around published test numbers: each would pass as a card's.</summary>
		private const string BANK="4012888888881881";
		private const string BANK_CLINIC="5105105105105100";
		private const string BANK_PRACTICE="5555555555554444";
		private const string CUSTOMER="CU-3782 822463 10005";

		private static string TextsOf(JournalEntry journalEntry) {
			return string.Join("|",journalEntry.Memo,journalEntry.Payee,journalEntry.Notes,journalEntry.CheckNumber);
		}

		private static JournalEntry EntryOf(long transactionNum,string text) {
			return new JournalEntry { TransactionNum=transactionNum,DateDisplayed=DateTime.Today,DebitAmt=20,Splits="",Memo=text,Payee=text,Notes=text,CheckNumber=text };
		}

		[TestMethod]
		public void AccountingEntry_EachWayOfSaving_MasksItsTexts_ThePracticesOwnNumbersStay() {
			PrefT.UpdateString(PrefName.PracticeBankNumber,"Example Bank\r\n125000024 "+BANK_PRACTICE);
			Clinic clinic=ClinicT.CreateClinic("Typed notes");
			clinic.BankNumber=BANK_CLINIC;
			Clinics.Update(clinic);
			Clinics.RefreshCache();
			Accounts.Insert(new Account { Description="Checking (synthetic)",AcctType=AccountType.Asset,BankNumber=BANK,Inactive=true });
			Accounts.RefreshCache();
			Suppliers.Insert(new Supplier { Name="Example Dental Supply",Phone="",CustomerId=CUSTOMER,Website="",UserName="",Password="",Note="" });
			const string CARD="card 4111 1111 1111 1111";
			const string MASKED="card XXXX XXXX XXXX 1111";
			//Stay: the practice's own, as they are kept and in other groups, and what is no card's (one fails the check digit).
			string own=" bank "+BANK+", 4012-8888-8888-1881, "+BANK_CLINIC+", "+BANK_PRACTICE+", customer "+CUSTOMER+", 378282246310005, invoice 4111111111111112, call 425-555-0123";
			string typed=CARD+own;
			string stored=MASKED+own;
			string four(string text) => string.Join("|",text,text,text,text);
			Transaction transaction=new Transaction();
			Transactions.Insert(transaction);
			//A new entry: the window's, a split's, and the ones that the program makes for a deposit or a payment.
			JournalEntry journalEntry=EntryOf(transaction.TransactionNum,typed);
			JournalEntries.Insert(journalEntry);
			Assert.AreEqual(four(stored),TextsOf(JournalEntries.GetForTrans(transaction.TransactionNum)[0]));
			//One that an earlier version stored, and of which something else is changed.
			foreach(string column in new[] { "Memo","Payee","Notes","CheckNumber" }) {
				DataCore.NonQ("UPDATE journalentry SET "+column+"='"+POut.String(typed)+"' WHERE JournalEntryNum="+POut.Long(journalEntry.JournalEntryNum));
			}
			journalEntry=JournalEntries.GetForTrans(transaction.TransactionNum)[0];
			journalEntry.DebitAmt=30;
			JournalEntries.Update(journalEntry);
			Assert.AreEqual(four(typed),TextsOf(JournalEntries.GetForTrans(transaction.TransactionNum)[0]),"Nobody changed the texts.");
			//Through the list of the window: one text is changed, and an entry is added.  The line in the log has no card number, of the old payee either.
			List<JournalEntry> listJournalEntriesOld=JournalEntries.GetForTrans(transaction.TransactionNum);
			List<JournalEntry> listJournalEntries=JournalEntries.GetForTrans(transaction.TransactionNum);
			listJournalEntries[0].Payee="Example "+typed;
			listJournalEntries.Add(EntryOf(transaction.TransactionNum,typed));
			TypedNotes.OfEntries(listJournalEntries,listJournalEntriesOld);
			string changes=JournalEntries.GetAuditChangeText(listJournalEntriesOld,listJournalEntries);
			Assert.IsTrue(changes.Contains("'"+stored+"' -> 'Example "+stored+", "+stored+"'"),changes);
			JournalEntries.UpdateList(listJournalEntriesOld,listJournalEntries);
			List<JournalEntry> listStored=JournalEntries.GetForTrans(transaction.TransactionNum);
			Assert.AreEqual(string.Join("|",typed,"Example "+stored,typed,typed),TextsOf(listStored[0]),"The one that was changed.");
			Assert.AreEqual(four(stored),TextsOf(listStored[1]));
		}

		///<summary>The opposite entries of a void copy the memo of the payment's, which is a new text then.</summary>
		[TestMethod]
		public void AccountingEntry_ACopy_IsANewText() {
			Transaction transaction=new Transaction();
			Transactions.Insert(transaction);
			JournalEntry journalEntry=EntryOf(transaction.TransactionNum,"Payment");
			JournalEntries.Insert(journalEntry);
			DataCore.NonQ("UPDATE journalentry SET Memo='Payment - card 4111 1111 1111 1111' WHERE JournalEntryNum="+POut.Long(journalEntry.JournalEntryNum));
			JournalEntry journalEntryVoid=EntryOf(transaction.TransactionNum,"");
			journalEntryVoid.Memo="Void - "+JournalEntries.GetForTrans(transaction.TransactionNum)[0].Memo;
			JournalEntries.Insert(journalEntryVoid);
			Assert.AreEqual("Void - Payment - card XXXX XXXX XXXX 1111",JournalEntries.GetForTrans(transaction.TransactionNum)[1].Memo);
		}
		#endregion Accounting

		///<summary>An ID with letters between its digits, as on the plan: the digits before the letters alone would pass as a card's number, typed in one piece or in the groups of a card. The IDs are invented
		///around a published test number.</summary>
		[TestMethod]
		[DataRow("30569309025904AB56")]
		[DataRow("3056-9309025904-AB56")]
		[DataRow("3056 930902 5904 AB56")]
		public void AnIdWithLettersInside_Stays_AsOnThePlan_AndWithoutItsLetters(string id) {
			Patient patient=PatientT.CreatePatient(lName:"Sample",fName:"Alex");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Typed notes").CarrierNum,groupNum:"70");
			PatPlanT.CreatePatPlan(1,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum,id).InsSubNum);
			string text="Member "+id+" (30569309025904AB56, 3056930902590456), card 4111 1111 1111 1111";
			Assert.AreEqual("Member "+id+" (30569309025904AB56, 3056930902590456), card XXXX XXXX XXXX 1111",TypedNotes.OfCommlog(text,null,patient.PatNum));
			Assert.AreEqual("Member XXXXXXXXXX5904AB56",TypedNotes.OfCommlog("Member 30569309025904AB56",null,_patient.PatNum),"Another patient's.");
		}
	}
}
