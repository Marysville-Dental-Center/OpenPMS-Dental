// BUGS-SIGNED-NOTES (docs/port-notes/BUGS-SIGNED-NOTES.md): the tools of Database Maintenance that clean notes leave a signed note as it is, so that its signature stays valid, and
// name it in their log; the query of the port note finds the signatures an earlier release broke; a zero date is repaired in every column, also where the column's own default is a
// zero date. On the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using OpenPmsDentalBusiness.UI;
using UnitTestsCore;
using SignatureBox=OpenPmsDental.UI.SignatureBox;

namespace BDBMTests {
	[TestClass]
	public class SignedNotesDbTests {
		private const string POINTS="5,5;6.5,7;20,22;30,31;0,0;40,41";
		private static readonly string _tabs=new string('\t',40);
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,15);

		[TestInitialize]
		public void Init() {
			BDbmDb.Begin();
		}

		#region Signatures
		private static string Sign(string keyData) {
			return SigBox.EncryptSigString(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(keyData)),POINTS);
		}

		///<summary>As the program's signature box checks it (SignatureBoxWrapper, its default mode).</summary>
		private static bool IsValid(string keyData,string signature) {
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(keyData);
			signatureBox.SetSigString(signature);
			return signatureBox.NumberOfTabletPoints()>0;
		}

		///<summary>The key of the Commlog window (FrmCommItem.GetSignatureKey).</summary>
		private static string KeyOf(Commlog commlog) {
			return commlog.UserNum.ToString()+commlog.CommDateTime+commlog.Mode_+commlog.SentOrReceived+commlog.Note;
		}

		///<summary>An entry whose text is exactly note, signed over it or not.</summary>
		private static long NewCommlog(long patNum,string note,bool isSigned) {
			Commlog commlog=new Commlog { PatNum=patNum,CommDateTime=_dateTime,Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Received,UserNum=7,Note=note };
			commlog.Signature=isSigned ? Sign(KeyOf(commlog)) : "";
			commlog.Note="x";
			CommlogCrud.Insert(commlog);
			BDbmDb.SetText("commlog","Note","CommlogNum",commlog.CommlogNum,note);
			return commlog.CommlogNum;
		}

		private static bool IsCommlogValid(long commlogNum) {
			Commlog commlog=Commlogs.GetOne(commlogNum);
			return IsValid(KeyOf(commlog),commlog.Signature);
		}

		///<summary>One version of a procedure's note, whose text is exactly note.</summary>
		private static long NewProcNote(Procedure procedure,string note,bool isSigned,bool isSecond=false) {
			string signature=isSigned ? Sign((note+7).Replace("\r\n","\n")) : "";
			long procNoteNum=ProcNoteCrud.Insert(new ProcNote { PatNum=procedure.PatNum,ProcNum=procedure.ProcNum,UserNum=7,EntryDateTime=_dateTime,Note="x",
				Signature=isSecond ? "" : signature,Signature2=isSecond ? signature : "" });
			BDbmDb.SetText("procnote","Note","ProcNoteNum",procNoteNum,note);
			return procNoteNum;
		}

		private static bool IsProcNoteValid(long procNoteNum) {
			Procedure procedure=new Procedure { Note=Note(procNoteNum),UserNum=7 };
			return IsValid(Procedures.GetSignatureKeyData(procedure),BDbmDb.GetText("procnote","Signature","ProcNoteNum",procNoteNum));
		}

		private static string Note(long procNoteNum) {
			return BDbmDb.GetText("procnote","Note","ProcNoteNum",procNoteNum);
		}

		private static string CommlogNote(long commlogNum) {
			return BDbmDb.GetText("commlog","Note","CommlogNum",commlogNum);
		}
		#endregion Signatures

		[TestMethod]
		public void NotesWhiteSpace_LeavesASignedNoteAsItIs_AndNamesIt() {
			DatabaseMaintenances.NotesWithTooMuchWhiteSpace(true,DbmMode.Fix);//start clean: only signed rows can be left
			Patient patient=BDbmDb.CreatePatient("SignedSpace");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",50);
			List<string> listNotes=new List<string> { "Called"+_tabs+"back","Called"+string.Concat(Enumerable.Repeat("\r\n",40))+"back","Called"+new string(' ',400)+"back",
				"Called"+string.Concat(Enumerable.Repeat("\t \r\n",50))+"back" };//one for each of the tool's four passes
			List<long> listCommlogNums=listNotes.Select(x => NewCommlog(patient.PatNum,x,isSigned:true)).ToList();
			List<long> listProcNoteNums=listNotes.Select(x => NewProcNote(procedure,x,isSigned:true)).ToList();
			long procNoteNumSecond=NewProcNote(procedure,listNotes[0],isSigned:true,isSecond:true);//a group note that only the second signer signed
			long commlogNumUnsigned=NewCommlog(patient.PatNum,listNotes[0],isSigned:false);
			long procNoteNumUnsigned=NewProcNote(procedure,listNotes[0],isSigned:false);
			string logCheck=DatabaseMaintenances.NotesWithTooMuchWhiteSpace(false,DbmMode.Check);
			StringAssert.Contains(logCheck,"Notes with too much white space found: 2\r\n","The signed ones are not to be fixed.");
			StringAssert.Contains(logCheck,"commlog.Note: 4 signed, left as they are: CommlogNum "+string.Join(", ",listCommlogNums));
			string log=DatabaseMaintenances.NotesWithTooMuchWhiteSpace(true,DbmMode.Fix);
			StringAssert.Contains(log,"Notes with too much white space fixed: 2\r\n");
			StringAssert.Contains(log,"commlog.Note: 4 signed, left as they are: CommlogNum "+string.Join(", ",listCommlogNums));
			StringAssert.Contains(log,"procnote.Note: 5 signed, left as they are: ProcNoteNum "+string.Join(", ",listProcNoteNums)+", "+procNoteNumSecond);
			for(int i=0;i<listNotes.Count;i++) {
				Assert.AreEqual(listNotes[i],CommlogNote(listCommlogNums[i]));
				Assert.IsTrue(IsCommlogValid(listCommlogNums[i]));
				Assert.AreEqual(listNotes[i],Note(listProcNoteNums[i]));
				Assert.IsTrue(IsProcNoteValid(listProcNoteNums[i]));
			}
			Assert.AreEqual(listNotes[0],Note(procNoteNumSecond));
			Assert.AreEqual("Calledback",CommlogNote(commlogNumUnsigned));
			Assert.AreEqual("Calledback",Note(procNoteNumUnsigned));
			StringAssert.Contains(DatabaseMaintenances.NotesWithTooMuchWhiteSpace(false,DbmMode.Fix),"4 signed","Said again, also when nothing else is found.");
		}

		///<summary>A signature over a note that has the character 0 in it is valid today: what was signed is what the database gives back.</summary>
		[TestMethod]
		public void SpecialCharacters_LeavesASignedNoteAsItIs_AndNamesIt() {
			DatabaseMaintenances.FixSpecialCharacters();
			Patient patient=BDbmDb.CreatePatient("SignedZero");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",50);
			const string note="Called\0 back";
			long commlogNum=NewCommlog(patient.PatNum,note,isSigned:true);
			long procNoteNum=NewProcNote(procedure,note,isSigned:true);
			Assert.IsTrue(IsCommlogValid(commlogNum) && IsProcNoteValid(procNoteNum),"valid with the character 0");
			long commlogNumUnsigned=NewCommlog(patient.PatNum,note,isSigned:false);
			long procNoteNumUnsigned=NewProcNote(procedure,note,isSigned:false);
			string logCheck=DatabaseMaintenances.SpecialCharactersInNotes(false,DbmMode.Check);
			StringAssert.Contains(logCheck,"2 total special characters found.");
			StringAssert.Contains(logCheck,"commlog.Note: 1 signed, left as they are: CommlogNum "+commlogNum);
			string log=DatabaseMaintenances.FixSpecialCharacters();
			Assert.AreEqual("commlog.Note: 1 signed, left as they are: CommlogNum "+commlogNum+"\r\nprocnote.Note: 1 signed, left as they are: ProcNoteNum "+procNoteNum+"\r\n",log);
			Assert.AreEqual(note,CommlogNote(commlogNum));
			Assert.AreEqual(note,Note(procNoteNum));
			Assert.IsTrue(IsCommlogValid(commlogNum) && IsProcNoteValid(procNoteNum));
			Assert.AreEqual("Called back",CommlogNote(commlogNumUnsigned));
			Assert.AreEqual("Called back",Note(procNoteNumUnsigned));
			//What the tool did until now: the text without the character is not what was signed.
			BDbmDb.SetText("procnote","Note","ProcNoteNum",procNoteNum,"Called back");
			Assert.IsFalse(IsProcNoteValid(procNoteNum));
			DataCore.NonQ("DELETE FROM commlog WHERE CommlogNum="+commlogNum);
			DataCore.NonQ("DELETE FROM procnote WHERE ProcNoteNum="+procNoteNum);
		}

		///<summary>A symbol that POut.String changes in a query was found with every check and never removed.</summary>
		[TestMethod]
		public void SpecialCharacters_RemovesASymbolThatPOutChanges() {
			Patient patient=BDbmDb.CreatePatient("Symbol");
			long aptNum=AppointmentCrud.Insert(new Appointment { PatNum=patient.PatNum,AptDateTime=_dateTime,Pattern="/XX/" });
			BDbmDb.SetText("appointment","Note","AptNum",aptNum,"Sun \u2600 note");
			DatabaseMaintenances.FixSpecialCharacters();
			Assert.AreEqual("Sun  note",BDbmDb.GetText("appointment","Note","AptNum",aptNum));
			Assert.IsFalse(DatabaseMaintenances.SpecialCharactersInNotes(true,DbmMode.Check).Contains("doesn't work"));
		}

		///<summary>The queries for an administrator, as the port note prints them.</summary>
		[TestMethod]
		public void TheQueriesOfThePortNote_FindTheBrokenSignatures_AndNoOther() {
			string[] arrayParts=File.ReadAllText(FindPortNote()).Replace("\r\n","\n").Split("```sql\n");
			Assert.AreEqual(4,arrayParts.Length,"three queries");
			List<string> listQueries=arrayParts.Skip(1).Select(x => x.Substring(0,x.IndexOf("```",StringComparison.Ordinal))).ToList();
			List<long> Run(int index) {
				return DataCore.GetTable(listQueries[index]).Rows.Cast<DataRow>().Select(x => Convert.ToInt64(x[0])).ToList();
			}
			Patient patient=BDbmDb.CreatePatient("Broken");
			long commlogNumGood=NewCommlog(patient.PatNum,"Called\r\nback \u00e9",isSigned:true);
			long commlogNumBroken=NewCommlog(patient.PatNum,"Called"+_tabs+"back",isSigned:true);
			BDbmDb.SetText("commlog","Note","CommlogNum",commlogNumBroken,"Calledback");
			CollectionAssert.Contains(Run(0),commlogNumBroken);
			CollectionAssert.DoesNotContain(Run(0),commlogNumGood);
			long NewProcedureWithNote(bool isBroken) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",50);
				long procNoteNum=NewProcNote(procedure,"Cleaned"+_tabs+"\r\npolished",isSigned:true);
				if(isBroken) {
					BDbmDb.SetText("procnote","Note","ProcNoteNum",procNoteNum,"Cleaned\r\npolished");
				}
				return procNoteNum;
			}
			long procNoteNumGood=NewProcedureWithNote(isBroken:false);
			long procNoteNumBroken=NewProcedureWithNote(isBroken:true);
			CollectionAssert.Contains(Run(1),procNoteNumBroken);
			CollectionAssert.DoesNotContain(Run(1),procNoteNumGood);
			long NewGroupNote(bool isBroken) {
				ProcedureCodeT.CreateProcCode(ProcedureCodes.GroupProcCode);
				Procedure procedureGroup=ProcedureT.CreateProcedure(patient,ProcedureCodes.GroupProcCode,ProcStat.EC,"",0);
				for(int i=0;i<2;i++) {
					ProcGroupItems.Insert(new ProcGroupItem { GroupNum=procedureGroup.ProcNum,ProcNum=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",50).ProcNum });
				}
				procedureGroup=Procedures.GetOneProc(procedureGroup.ProcNum,false);
				procedureGroup.UserNum=7;
				procedureGroup.Note="Visit"+_tabs+"done";
				string signature=Sign(GroupNotes.GetSignatureKey(procedureGroup,ProcGroupItems.GetForGroup(procedureGroup.ProcNum)));
				long procNoteNum=ProcNoteCrud.Insert(new ProcNote { PatNum=patient.PatNum,ProcNum=procedureGroup.ProcNum,UserNum=7,EntryDateTime=_dateTime,Note="x",Signature=signature });
				BDbmDb.SetText("procnote","Note","ProcNoteNum",procNoteNum,isBroken ? "Visitdone" : procedureGroup.Note);
				return procNoteNum;
			}
			long procNoteNumGroupGood=NewGroupNote(isBroken:false);
			long procNoteNumGroupBroken=NewGroupNote(isBroken:true);
			CollectionAssert.Contains(Run(2),procNoteNumGroupBroken);
			CollectionAssert.DoesNotContain(Run(2),procNoteNumGroupGood);
			CollectionAssert.DoesNotContain(Run(1),procNoteNumGroupGood,"a group note has its own key");
		}

		private static string FindPortNote() {
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				string path=Path.Combine(directoryInfo.FullName,"docs","port-notes","BUGS-SIGNED-NOTES.md");
				if(File.Exists(path)) {
					return path;
				}
			}
			throw new FileNotFoundException("The port note is not above the test's folder.");
		}

		#region Zero dates
		///<summary>Every column where DEFAULT is a zero date itself, or there is no default: the schema's own, all of them.</summary>
		private static readonly string[] _arrayColumnsZero={ "anestheticrecord.AnestheticDate","anesthmedsintake.IntakeDate","anesthmedsinventoryadj.TimeStamp","benefityearlymax.BenefitDateTEntry","commlog.CommDateTime",
			"emailmessage.MsgDateTime","payment.PayDate","payplan.PayPlanDate","paysplit.ProcDate","perioexam.ExamDate","refattach.RefDate","rxpat.RxDate","schedule.SchedDate",
			"screen.Birthdate","screengroup.SGDate","securitylog.LogDateTime" };

		[TestMethod]
		public void DatesNoZeros_RepairsAlsoWhereTheDefaultIsAZeroDate() {
			DataTable table=DataCore.GetTable("SELECT CONCAT(cols.TABLE_NAME,'.',cols.COLUMN_NAME) FROM information_schema.COLUMNS cols "
				+"INNER JOIN information_schema.TABLES tabs ON tabs.TABLE_SCHEMA=cols.TABLE_SCHEMA AND tabs.TABLE_NAME=cols.TABLE_NAME AND tabs.TABLE_TYPE='BASE TABLE' "
				+"WHERE cols.TABLE_SCHEMA=DATABASE() AND cols.DATA_TYPE IN('datetime','date','timestamp') AND cols.IS_NULLABLE='NO' "
				+"AND (cols.COLUMN_DEFAULT IS NULL OR cols.COLUMN_DEFAULT LIKE '%0000-00-00%') ORDER BY cols.TABLE_NAME,cols.COLUMN_NAME");
			CollectionAssert.AreEqual(_arrayColumnsZero,table.Rows.Cast<DataRow>().Select(x => x[0].ToString()).ToArray());
			foreach(string column in _arrayColumnsZero) {
				string[] arrayNames=column.Split('.');
				DataCore.NonQ("INSERT INTO "+arrayNames[0]+" ("+arrayNames[1]+") VALUES ('0000-00-00')");
			}
			string logCheck=DatabaseMaintenances.DatesNoZeros(false,DbmMode.Breakdown);
			DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix);
			try {
				foreach(string column in _arrayColumnsZero) {
					string[] arrayNames=column.Split('.');
					StringAssert.Contains(logCheck,column+": Keys (");
					Assert.AreEqual("0",Count(arrayNames[0],arrayNames[1],"0000-00-00"),column);
					Assert.AreEqual("1",Count(arrayNames[0],arrayNames[1],"0001-01-01"),column);
				}
				Assert.AreEqual("",DatabaseMaintenances.DatesNoZeros(false,DbmMode.Check));
			}
			finally {
				foreach(string column in _arrayColumnsZero) {
					string[] arrayNames=column.Split('.');
					DataCore.NonQ("DELETE FROM "+arrayNames[0]+" WHERE "+arrayNames[1]+"<'0001-01-02'");
				}
			}
		}

		///<summary>The date of a signed row stays, where the signature's key has it. (The program reads a zero date as 0001-01-01, so the signature fits either way.)</summary>
		[TestMethod]
		public void DatesNoZeros_LeavesTheDateOfASignedRow_AndNamesIt() {
			Patient patient=BDbmDb.CreatePatient("SignedDate");
			Procedure procedureGroup=ProcedureT.CreateProcedure(patient,ProcedureCodeT.CreateProcCode(ProcedureCodes.GroupProcCode).ProcCode,ProcStat.EC,"",0);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",50);
			NewProcNote(procedureGroup,"Visit",isSigned:true);
			NewProcNote(procedure,"Cleaned",isSigned:true);//its key has no date
			Commlog commlog=new Commlog { PatNum=patient.PatNum,CommDateTime=DateTime.MinValue,UserNum=7,Note="Called" };
			commlog.Signature=Sign(KeyOf(commlog));
			CommlogCrud.Insert(commlog);
			long treatPlanNum=TreatPlanCrud.Insert(new TreatPlan { PatNum=patient.PatNum,Signature="",SignaturePractice="synthetic",Heading="Synthetic" });
			long orthoChartRowNum=OrthoChartRowCrud.Insert(new OrthoChartRow { PatNum=patient.PatNum,Signature="synthetic" });
			(string table,string column,string key,long num)[] arraySigned={ ("commlog","CommDateTime","CommlogNum",commlog.CommlogNum),("orthochartrow","DateTimeService","OrthoChartRowNum",orthoChartRowNum),
				("procedurelog","DateEntryC","ProcNum",procedureGroup.ProcNum),("procedurelog","ProcDate","ProcNum",procedureGroup.ProcNum),("treatplan","DateTP","TreatPlanNum",treatPlanNum) };
			foreach((string table,string column,string key,long num) in arraySigned) {
				DataCore.NonQ("UPDATE "+table+" SET "+column+"='0000-00-00' WHERE "+key+"="+num);
			}
			DataCore.NonQ("UPDATE procedurelog SET ProcDate='0000-00-00' WHERE ProcNum="+procedure.ProcNum);
			string log=DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix);
			StringAssert.Contains(log,"Number of rows with invalid dates fixed: 1\r\n");
			foreach((string table,string column,string key,long num) in arraySigned) {
				StringAssert.Contains(log,table+"."+column+": 1 signed, left as they are: "+key+" "+num+"\r\n");
				Assert.AreEqual("1",DataCore.GetTable("SELECT COUNT(*) FROM "+table+" WHERE "+column+"='0000-00-00' AND "+key+"="+num).Rows[0][0].ToString(),table);
			}
			Assert.AreEqual("0",Count("procedurelog","ProcDate","0000-00-00' AND ProcNum='"+procedure.ProcNum));
			Assert.IsTrue(IsCommlogValid(commlog.CommlogNum),"with the zero date");
			DataCore.NonQ("UPDATE commlog SET CommDateTime='0001-01-01' WHERE CommlogNum="+commlog.CommlogNum);
			Assert.IsTrue(IsCommlogValid(commlog.CommlogNum),"and with the program's empty date");
			foreach((string table,string column,string key,long num) in arraySigned) {//for the other test
				DataCore.NonQ("UPDATE "+table+" SET "+column+"='0001-01-01' WHERE "+key+"="+num);
			}
		}

		private static string Count(string tableName,string columnName,string date) {
			return DataCore.GetTable("SELECT COUNT(*) FROM "+tableName+" WHERE "+columnName+"='"+date+"'").Rows[0][0].ToString()!;
		}

		[TestMethod]
		public void ValueForAZeroDate() {
			Assert.AreEqual("DEFAULT",DatabaseMaintenances.GetValueForZeroDate("'0001-01-01'",false,"date"));
			Assert.AreEqual("DEFAULT",DatabaseMaintenances.GetValueForZeroDate("current_timestamp()",false,"timestamp"));
			Assert.AreEqual("DEFAULT",DatabaseMaintenances.GetValueForZeroDate("NULL",true,"datetime"));
			Assert.AreEqual("'0001-01-01'",DatabaseMaintenances.GetValueForZeroDate("'0000-00-00 00:00:00'",false,"datetime"));
			Assert.AreEqual("'0001-01-01'",DatabaseMaintenances.GetValueForZeroDate("",false,"datetime"));
			Assert.AreEqual("NOW()",DatabaseMaintenances.GetValueForZeroDate("'0000-00-00 00:00:00'",false,"timestamp"));
		}
		#endregion Zero dates
	}
}
