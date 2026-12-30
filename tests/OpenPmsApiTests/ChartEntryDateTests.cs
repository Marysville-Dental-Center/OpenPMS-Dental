// The date box of the Chart's Enter Treatment tab: with a date that is none nothing is entered and nothing is set complete. The rig is that of ChartModuleTests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class ChartModuleTests {
		private static string GetProceduresOf(Patient patient) {
			return string.Join(" ",DataCore.GetTable("SELECT ProcNum,ProcStatus,ProcDate,DateTP FROM procedurelog WHERE PatNum="+POut.Long(patient.PatNum)+" ORDER BY ProcNum").Rows.Cast<DataRow>()
				.Select(x => x["ProcNum"]+"-"+x["ProcStatus"]+"-"+x["ProcDate"]+"-"+x["DateTP"]));
		}

		///<summary>Before, the procedures got today's date.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WithADateThatIsNone_NothingIsEntered_AndNothingSetComplete() {
			const string TYPED_DATE="13/45/2026";
			int countAsked=0;
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_chartDb.Anna);
				string before=GetProceduresOf(_chartDb.Anna);
				Control textDate=moduleRig.Get<Control>("textDate");
				textDate.Text=TYPED_DATE;
				int index=moduleRig.Prog.ListGridRows.FindIndex(x => x.Tag is DataRow dataRow && dataRow["ProcNum"].ToString()!="0");
				Assert.IsTrue(index>=0,"A procedure in the list.");
				moduleRig.Prog.SetSelected(index,true);
				moduleRig.Call("MenuItemSetSelectedProcsStatus",ProcStat.C);
				countAsked++;
				moduleRig.Call("MenuItemSetSelectedProcsStatus",ProcStat.EO);
				countAsked++;
				typeof(OpenPmsDental.ControlChart).GetField("_procStatNew",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)!
					.SetValue(moduleRig.Module,ProcStat.C);
				moduleRig.Get<Control>("textProcCode").Text="D0120";
				moduleRig.Call("EnterTypedCode");
				countAsked++;
				moduleRig.Call("ProcButtonClicked",null,null);
				countAsked++;
				moduleRig.Call("butAddProc_Click",null,EventArgs.Empty);
				countAsked++;
				Assert.AreEqual(TYPED_DATE,textDate.Text,"What was typed stays, to be corrected.");
				Assert.AreEqual("D0120",moduleRig.Get<Control>("textProcCode").Text);
				Assert.AreEqual(before,GetProceduresOf(_chartDb.Anna));
				foreach(string right in new[] { "","3/2/2026","03022026" }) {//as before
					textDate.Text=right;
					Assert.IsTrue((bool)moduleRig.Call("IsEntryDateValid")!,right);
				}
			});
			Assert.AreEqual(countAsked,listMessages.Count(x => x.Contains("Please enter a valid date.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			Assert.AreEqual(countAsked,listMessages.Count,string.Join(" | ",listMessages));
		}
	}
}
