// SIGNED-TEXTS (docs/port-notes/SIGNED-TEXTS.md): what is signed is what is stored. The texts that are signed, each as the database gives it back after the program's own save, and an appended note signed in
// its window. Also the Setup Wizard's fee import, found in the same readings. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SignedTextsDbTests {
		///<summary>A tick, a telephone, an old and a new emoji, a mathematical letter, half a sign, a family of three joined into one, and a letter with an accent, on two lines.</summary>
		private const string TYPED="Told \u2713 \u260E \uD83D\uDE00 \uD83E\uDEE0 \uD835\uDC00 \uD83D! \uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67 caf\u00E9\nand called";
		///<summary>Of the three joined, the joiners stay between three replacement characters.</summary>
		private const string KEPT="Told \u2713 \u260E \uFFFD \uFFFD \uFFFD \uFFFD! \uFFFD\u200D\uFFFD\u200D\uFFFD caf\u00E9\nand called";
		private Patient _patient=null!;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
		}

		private static string Stored(string table,string column,string key,long num) {
			return PIn.String(DataCore.GetTable("SELECT "+column+" FROM "+table+" WHERE "+key+"="+POut.Long(num)).Rows[0][0].ToString());
		}

		[TestMethod]
		public void EachSignedText_IsInTheFormInWhichItIsStored() {
			Assert.AreEqual(KEPT.Replace("\n","\r\n"),SignedTexts.Note(TYPED));
			Assert.AreEqual(KEPT,SignedTexts.Value(TYPED));
			Assert.AreEqual("a\uFFFD\uFFFDb",SignedTexts.Value("a\uDE00\uD83Db"),"two halves the wrong way round are two");
			Assert.AreEqual(SignedTexts.Note(TYPED),SignedTexts.Note(SignedTexts.Note(TYPED)),"the same again");
			Commlog commlog=new Commlog { PatNum=_patient.PatNum,CommDateTime=DateTime.Now,Note=TYPED,Signature="" };
			Commlogs.Insert(commlog);
			Assert.AreEqual(SignedTexts.Note(TYPED),Stored("commlog","Note","CommlogNum",commlog.CommlogNum));
			long procNoteNum=ProcNotes.Insert(new ProcNote { PatNum=_patient.PatNum,ProcNum=1,Note=TYPED,Signature="" });
			Assert.AreEqual(SignedTexts.Note(TYPED),Stored("procnote","Note","ProcNoteNum",procNoteNum));
			long documentNum=OpenPmsDentalBusiness.Crud.DocumentCrud.Insert(new Document { PatNum=_patient.PatNum,Note=TYPED });
			Assert.AreEqual(SignedTexts.Value(TYPED),Stored("document","Note","DocNum",documentNum));
			long treatPlanNum=TreatPlans.Insert(new TreatPlan { PatNum=_patient.PatNum,Note="",SignatureText=TYPED,SignaturePracticeText="" });
			Assert.AreEqual(SignedTexts.Value(TYPED),Stored("treatplan","SignatureText","TreatPlanNum",treatPlanNum));
			long orthoChartNum=OpenPmsDentalBusiness.Crud.OrthoChartCrud.Insert(new OrthoChart { FieldName="Wire",FieldValue=TYPED });
			Assert.AreEqual(SignedTexts.Value(TYPED),Stored("orthochart","FieldValue","OrthoChartNum",orthoChartNum));
			long sheetFieldNum=OpenPmsDentalBusiness.Crud.SheetFieldCrud.Insert(new SheetField { FieldName="misc",FieldValue=TYPED });
			Assert.AreEqual(SignedTexts.Value(TYPED),Stored("sheetfield","FieldValue","SheetFieldNum",sheetFieldNum));
			long eFormFieldNum=OpenPmsDentalBusiness.Crud.EFormFieldCrud.Insert(new EFormField { ValueString=TYPED });
			Assert.AreEqual(SignedTexts.Value(TYPED),Stored("eformfield","ValueString","EFormFieldNum",eFormFieldNum));
		}

		///<summary>A row read back is the same as the object that was saved, and an update with the same text changes nothing. In a query the text is the same as in a parameter.</summary>
		[TestMethod]
		public void ARowReadBack_IsWhatWasSaved() {
			Commlog commlog=new Commlog { PatNum=_patient.PatNum,CommDateTime=DateTime.Today,Note=SignedTexts.Note(TYPED),Signature="" };
			Commlogs.Insert(commlog);
			Commlog commlogRead=Commlogs.GetOne(commlog.CommlogNum);
			Assert.AreEqual(commlog.Note,commlogRead.Note);
			Assert.AreEqual(commlog.Note,SignedTexts.Note(commlogRead.Note));
			DataCore.NonQ("UPDATE commlog SET Note='"+POut.String(TYPED)+"' WHERE CommlogNum="+POut.Long(commlog.CommlogNum));
			Assert.AreEqual(KEPT,Stored("commlog","Note","CommlogNum",commlog.CommlogNum));
		}

		[TestMethod]
		public void TheTextsBeforeASignature_ArePutInThatForm() {
			EFormField eFormField=new EFormField { FieldType=EnumEFormFieldType.TextField,ValueString=TYPED };
			EForms.FinishAnswers(new List<EFormField> { eFormField },"");
			Assert.AreEqual(SignedTexts.Value(TYPED),eFormField.ValueString);
			Assert.AreEqual(SignedTexts.Value(TYPED),new TreatPlanSignBox { TypedName=TYPED }.TypedName);
		}

		///<summary>The signature was over the text as typed, and shown as invalid as soon as the note was opened again.</summary>
		[TestMethod]
		public void AnAppendedNoteWithAnEmoji_Signed_IsValidWhenItIsRead() {
			Procedure procedure=ProcedureT.CreateProcedure(_patient,"D1110",ProcStat.C,"",50);
			Procedure procedureOld=procedure.Copy();
			procedure.Note="Cleaning";
			Procedures.Update(procedure,procedureOld);
			WindowRig.Run(() => {
				using FormProcNoteAppend formProcNoteAppend=new FormProcNoteAppend { ProcedureCur=Procedures.GetOneProc(procedure.ProcNum,true) };
				Assert.AreNotEqual(IntPtr.Zero,formProcNoteAppend.Handle);
				WindowRig.Get<Control>(formProcNoteAppend,"textNotes").Text=formProcNoteAppend.ProcedureCur.Note;
				WindowRig.Get<Control>(formProcNoteAppend,"textAppended").Text=TYPED;
				SignatureBoxWrapper signatureBoxWrapper=WindowRig.Get<SignatureBoxWrapper>(formProcNoteAppend,"signatureBoxWrapper");
				WindowRig.Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(5,5),new PointF(6,7),new PointF(20,22) });
				WindowRig.Call(formProcNoteAppend,"butSave_Click");
				Procedure procedureRead=Procedures.GetOneProc(procedure.ProcNum,true);
				StringAssert.Contains(procedureRead.Note,SignedTexts.Note(TYPED));
				Assert.AreNotEqual("",procedureRead.Signature);
				using SignatureBoxWrapper signatureBoxWrapperRead=new SignatureBoxWrapper();
				signatureBoxWrapperRead.FillSignature(procedureRead.SigIsTopaz,Procedures.GetSignatureKeyData(procedureRead),procedureRead.Signature);
				Assert.IsTrue(signatureBoxWrapperRead.IsValid);
			});
		}

		///<summary>api-insurance-setup.md, section 9: the line of each fee had a comma with nothing before it.</summary>
		[TestMethod]
		public void TheSetupWizardsFeeImport_LeavesTheLineOfTheFeeTools() {
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("D0120");
			FeeSched feeSched=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,"Import "+Guid.NewGuid().ToString("N").Substring(0,6));
			FeeScheds.RefreshCache();
			string path=Path.Combine(Path.GetTempPath(),"opms-fees-"+Guid.NewGuid().ToString("N")+".txt");
			try {
				foreach(string amount in new[] { "40.00","45.00" }) {
					File.WriteAllText(path,procedureCode.ProcCode+"\t"+amount);
					FeeL.ImportFees(path,feeSched.FeeSchedNum,0,0);
				}
			}
			finally {
				File.Delete(path);
			}
			List<string> listTexts=DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+(int)EnumPermType.ProcFeeEdit+" AND FKey="+procedureCode.CodeNum+" ORDER BY SecurityLogNum")
				.Rows.Cast<System.Data.DataRow>().Select(x => x[0].ToString()!).Where(x => x.Contains(feeSched.Description)).ToList();
			Assert.AreEqual(2,listTexts.Count);
			StringAssert.StartsWith(listTexts[0],"Procedure: "+procedureCode.ProcCode+", New Fee: "+40.ToString("c")+", Fee Schedule: ");
			StringAssert.StartsWith(listTexts[1],"Procedure: "+procedureCode.ProcCode+", Old Fee: "+40.ToString("c")+", New Fee: "+45.ToString("c")+", Fee Schedule: ");
		}
	}
}
