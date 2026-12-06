// RX-IMPORT (docs/specs/rx-setup-import.md, section 7): the import on the scratch database (RxImportDb). A file of three rows adds three
// templates with every field, as Add New writes them (RxDefs.Insert); importing it again adds none; a changed Sig adds one. Synthetic
// templates only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace RXIMPORTTests {
	[TestClass]
	[DoNotParallelize]
	public class RxDefImportDbTests {
		[TestInitialize]
		public void Init() {
			RxImportDb.Begin();
		}

		///<summary>Reads the file and marks the rows already there, as Rx Setup does, then writes them, as the preview's Import does.</summary>
		private static RxDefImportWriteResult Import(string text) {
			RxDefImportResult result=RxDefImport.Parse(Encoding.UTF8.GetBytes(text));
			Assert.IsFalse(result.IsRefused,string.Join("\r\n",result.ListProblems));
			RxDefImport.MarkAlreadyThere(result.ListRows,RxDefs.Refresh());
			return RxDefImport.Write(result.ListRows,rxDef => RxDefs.Insert(rxDef));
		}

		[TestMethod]
		public void ThreeRows_AddThree_AgainNone_AChangedSigOne() {
			string drugTag="Testdrug "+System.Guid.NewGuid().ToString("N").Substring(0,8);
			string file="Drug,Sig,Disp,Refills,Notes,IsControlled,IsProcRequired,PatientInstruction,RxCui\r\n"
				+"\""+drugTag+" A, 500 mg\",Take 1 three times a day,21,0,\"Line one\nLine two\",0,1,Finish every capsule.,308191\r\n"
				+drugTag+" B,Take 1 every 6 hours as needed,20,1,,1,0,,0\r\n"
				+drugTag+" C,Rinse twice a day,1 bottle,2,,no,no,\"Do not swallow.\",\r\n";
			int countBefore=RxDefs.Refresh().Length;
			RxDefImportWriteResult writeResult=Import(file);
			Assert.AreEqual(3,writeResult.CountAdded);
			Assert.AreEqual(0,writeResult.RowNumberFailed);
			List<RxDef> listMine=RxDefs.Refresh().Where(x => x.Drug.StartsWith(drugTag)).OrderBy(x => x.Drug).ToList();
			Assert.AreEqual(3,listMine.Count);
			Assert.AreEqual(countBefore+3,RxDefs.Refresh().Length);
			RxDef rxDefA=listMine[0];
			Assert.AreEqual(drugTag+" A, 500 mg",rxDefA.Drug);
			Assert.AreEqual("Take 1 three times a day",rxDefA.Sig);
			Assert.AreEqual("21",rxDefA.Disp);
			Assert.AreEqual("0",rxDefA.Refills);
			Assert.AreEqual("Line one\r\nLine two",rxDefA.Notes);
			Assert.IsFalse(rxDefA.IsControlled);
			Assert.IsTrue(rxDefA.IsProcRequired);
			Assert.AreEqual("Finish every capsule.",rxDefA.PatientInstruction);
			Assert.AreEqual(308191,rxDefA.RxCui);
			Assert.IsTrue(listMine[1].IsControlled);
			Assert.AreEqual("1 bottle",listMine[2].Disp);
			Assert.AreEqual("Do not swallow.",listMine[2].PatientInstruction);
			//Again: every row is already there.
			writeResult=Import(file);
			Assert.AreEqual(0,writeResult.CountAdded);
			Assert.AreEqual(countBefore+3,RxDefs.Refresh().Length);
			//An edited file: only the changed row is added, as a new template; the old one stays.
			writeResult=Import(file.Replace("Rinse twice a day","Rinse three times a day"));
			Assert.AreEqual(1,writeResult.CountAdded);
			Assert.AreEqual(4,RxDefs.Refresh().Count(x => x.Drug.StartsWith(drugTag)));
			Assert.AreEqual(2,RxDefs.Refresh().Count(x => x.Drug==drugTag+" C"));
		}
	}
}
