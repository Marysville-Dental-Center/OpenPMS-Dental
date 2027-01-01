// The claim format 4010 is no longer sent (ClaimFormat4010; docs/decisions/owner-questions.md, 2026-12-28): Edit Clearinghouse does not offer it, shows it where it is stored, and saves the practice's row
// only with another format. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace BPROCTests {
	[TestClass]
	public class ClearinghouseFormatDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static FormClearinghouseEdit MakeWindow(ElectronicClaimFormat electronicClaimFormat) {
			Clearinghouse clearinghouse=new Clearinghouse { ClearinghouseNum=1,HqClearinghouseNum=1,Description="Synthetic connection",Payors="",ExportPath="",ResponsePath="",Password="",LoginID="",ClientProgram="",ISA02="",ISA04="",
				ISA05="ZZ",ISA07="ZZ",ISA08="SYNTHETIC",ISA15="T",GS03="SYNTHETIC",ISA16="",SeparatorData="",SeparatorSegment="",SenderTIN="",SenderName="",SenderTelephone="",LocationID="",Eformat=electronicClaimFormat };
			return new FormClearinghouseEdit { ClearinghouseHq=clearinghouse,ClearinghouseHqOld=clearinghouse.Copy(),ListClearinghousesClin=new List<Clearinghouse>(),ListClearinghousesClinOld=new List<Clearinghouse>() };
		}

		private static object? Ask(FormClearinghouseEdit formClearinghouseEdit,string method) {
			return typeof(FormClearinghouseEdit).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formClearinghouseEdit,null);
		}

		[TestMethod]
		public void AStored4010_IsShown_NotOffered_AndNotSaved() {
			List<string> listMessages=WindowRig.Run(() => {
				using FormClearinghouseEdit formClearinghouseEdit=MakeWindow(ElectronicClaimFormat.x837D_4010);
				Assert.AreNotEqual(IntPtr.Zero,formClearinghouseEdit.Handle);
				WindowRig.Call(formClearinghouseEdit,"FormClearinghouseEdit_Load");
				OpenPmsDental.UI.ComboBox comboFormat=WindowRig.Get<OpenPmsDental.UI.ComboBox>(formClearinghouseEdit,"comboFormat");
				CollectionAssert.AreEqual(Enum.GetValues(typeof(ElectronicClaimFormat)).Cast<ElectronicClaimFormat>().Where(x => x!=ElectronicClaimFormat.x837D_4010).ToList(),
					Enumerable.Range(0,comboFormat.Items.Count).Select(x => (ElectronicClaimFormat)comboFormat.Items.GetObjectAt(x)).ToList());
				Assert.AreEqual(ClaimFormat4010.TextShown,WindowRig.Get<string>(comboFormat,"_overrideText"));
				Assert.AreEqual(-1,comboFormat.SelectedIndex);
				Assert.AreEqual(false,Ask(formClearinghouseEdit,"ValidateFields"));
				comboFormat.SetSelectedEnum(ElectronicClaimFormat.x837D_5010_dental);
				Assert.AreEqual(ElectronicClaimFormat.x837D_5010_dental,Ask(formClearinghouseEdit,"GetFormat"));
				Assert.AreEqual(true,Ask(formClearinghouseEdit,"ValidateFields"));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],ClaimFormat4010.TextChooseAnother);
		}

		///<summary>By value: the formats after 4010 stand one place higher in the list than their number.</summary>
		[TestMethod]
		public void EveryOtherFormat_StaysAsItIsStored() {
			WindowRig.Run(() => {
				foreach(ElectronicClaimFormat electronicClaimFormat in Enum.GetValues(typeof(ElectronicClaimFormat)).Cast<ElectronicClaimFormat>().Where(x => x!=ElectronicClaimFormat.x837D_4010)) {
					using FormClearinghouseEdit formClearinghouseEdit=MakeWindow(electronicClaimFormat);
					Assert.AreNotEqual(IntPtr.Zero,formClearinghouseEdit.Handle);
					WindowRig.Call(formClearinghouseEdit,"FormClearinghouseEdit_Load");
					Assert.AreEqual(electronicClaimFormat,Ask(formClearinghouseEdit,"GetFormat"));
				}
			});
		}
	}
}
