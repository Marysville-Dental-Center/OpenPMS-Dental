// PARITY-WEB (docs/specs/parity-web.md, section 12): the messages of the Confirmation List before they go out, and the line in Recalls for Patient. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class ConfirmMessagesTests {
		private static ConfirmMessageRow Row(int index,long guarantor,string fName) {
			return new ConfirmMessageRow { Index=index,PatNum=index+1,Guarantor=guarantor,Name="Sample, "+fName,Address="555-555-010"+index,Patient=new Patient { FName=fName,Preferred="" },
				Appointment=new Appointment { AptNum=100+index,AptDateTime=new DateTime(2027,1,11,9,0,0).AddHours(index) } };
		}

		[TestMethod]
		public void Make_AFamilyGetsOneMessage_WithAllItsAppointments() {
			ProcDb.Begin();
			List<ConfirmMessageRow> listRows=new List<ConfirmMessageRow> { Row(0,1,"Jane"),Row(1,2,"Alex"),Row(2,2,"Sam"),Row(3,3,"Kim") };
			string Show(bool isGrouped) => string.Join(" # ",ConfirmMessages.Make(listRows,isGrouped,"[NameF]!","Family: [FamilyApptList]").Select(x => x.Index+" "+string.Join(",",x.ListAptNums)+" "+x.Text));
			Assert.AreEqual("0 100 Jane! # 1 101 Alex! # 2 102 Sam! # 3 103 Kim!",Show(isGrouped:false));
			string Line(int index) => PatComm.BuildAppointmentMessage(listRows[index].Patient,listRows[index].Appointment);
			Assert.AreEqual("0 100 Jane! # 2 101,102 Family: "+Line(1)+"\r\n"+Line(2)+" # 3 103 Kim!",Show(isGrouped:true));
		}

		///<summary>The e-mail for a family went out with the postcards' text, and the one of Setup was never used.</summary>
		[TestMethod]
		public void Window_HasTheTextsOfItsKind_AndAChangeIsForThisOnce() {
			ProcDb.Begin();
			foreach((PrefName prefName,string text) in new[] { (PrefName.ConfirmTextMessage,"Text [NameF]"),(PrefName.ConfirmTextFamMessage,"Text family [FamilyApptList]"),(PrefName.ConfirmEmailMessage,"Mail [NameF]"),
				(PrefName.ConfirmEmailFamMessage,"Mail family [FamilyApptList]"),(PrefName.ConfirmEmailSubject,"Your visit"),(PrefName.ConfirmPostcardFamMessage,"Card [FamilyApptList]") })
			{
				Prefs.UpdateString(prefName,text);
			}
			List<ConfirmMessageRow> listRows=new List<ConfirmMessageRow> { Row(0,1,"Jane"),Row(1,2,"Alex"),Row(2,2,"Sam") };
			WindowRig.Run(() => {
				using FormConfirmMessages formMail=new FormConfirmMessages(listRows,new List<string>(),isText:false,isGrouped:true);
				Assert.AreNotEqual(IntPtr.Zero,formMail.Handle);
				WindowRig.Call(formMail,"FormConfirmMessages_Load");
				Assert.AreEqual("Mail Jane",formMail.ListMessages[0].Text);
				StringAssert.StartsWith(formMail.ListMessages[1].Text,"Mail family Alex");
				Assert.AreEqual("Your visit|Send E-mails (2)",formMail.Subject+"|"+formMail.Text);
				using FormConfirmMessages formText=new FormConfirmMessages(listRows,new List<string> { "Example, Left" },isText:true,isGrouped:false);
				Assert.AreNotEqual(IntPtr.Zero,formText.Handle);
				WindowRig.Call(formText,"FormConfirmMessages_Load");
				GridOD grid=WindowRig.Get<GridOD>(formText,"gridMain");
				Assert.AreEqual("Text Jane|Text Alex|Text Sam|Left out: no wireless phone, or no consent to text messages.",string.Join("|",grid.ListGridRows.Select(x => x.Cells[3].Text)));
				TextBox textMessage=WindowRig.Get<TextBox>(formText,"textMessage");
				textMessage.Text="We open at 10 on Monday, [NameF]";
				WindowRig.Call(formText,"butSend_Click");
				Assert.AreEqual(DialogResult.OK,formText.DialogResult);
				Assert.AreEqual("We open at 10 on Monday, Alex",formText.ListMessages[1].Text);
				Assert.AreEqual("Text [NameF]",PrefC.GetString(PrefName.ConfirmTextMessage));
				formText.DialogResult=DialogResult.None;
				textMessage.Text=new string('x',161);
				WindowRig.Call(formText,"butSend_Click");
				Assert.AreEqual(DialogResult.None,formText.DialogResult,"too long for a text message");
			});
		}

		[TestMethod]
		public void Recalls_HasSeveralSpecial_CountsProphyAndPerioTogether() {
			ProcDb.Begin();
			Recall Make(long recallTypeNum) => new Recall { RecallTypeNum=recallTypeNum };
			Assert.AreNotEqual(0,RecallTypes.ProphyType);
			Assert.IsFalse(Recalls.HasSeveralSpecial(new List<Recall> { Make(RecallTypes.ProphyType),Make(999999),Make(999999) }));
			Assert.IsTrue(Recalls.HasSeveralSpecial(new List<Recall> { Make(RecallTypes.ProphyType),Make(RecallTypes.PerioType) }));
		}
	}
}
