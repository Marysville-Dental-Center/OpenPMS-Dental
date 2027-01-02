// PARITY-WEB (docs/specs/parity-web.md, section 1): Rx Manage says who looked last into the monitoring service. On a scratch database. Synthetic data only.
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
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RxManageMonitoringTests {
		[TestMethod]
		public void RxManage_SaysWhoLookedLast_AndWhen() {
			ProcDb.Begin();
			Patient patient=PatientT.CreatePatient(suffix:"RxLook",lName:"Sample",fName:"Jane");
			long provNum=ProviderT.CreateProvider("ExLook");
			RxPats.Insert(new RxPat { PatNum=patient.PatNum,ProvNum=provNum,RxDate=new DateTime(2026,12,20),Drug="Example drug",Sig="",Disp="",Refills="",Notes="" });
			Assert.AreEqual("Monitoring service: nobody has looked this patient up yet.",GetLabel(patient,isOn:true));
			long userNum=Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum;
			foreach((DateTime date,RxTypes rxTypes,long num) in new[] { (new DateTime(2026,12,14),RxTypes.BambooAccess,userNum),(new DateTime(2026,11,2),RxTypes.LogicoyAccess,0L) }) {
				RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=date,RxType=rxTypes,UserNum=num,Drug="",Sig="",Disp="",Refills="",Notes="" });
			}
			Assert.AreEqual("Monitoring service: last looked up 12/14/2026 by "+Userods.GetName(userNum)+".",GetLabel(patient,isOn:true));
			Assert.AreEqual("",GetLabel(patient,isOn:false),"Without the program link nothing is said.");
		}

		///<summary>The line of Rx Manage; "" when it isn't shown. The list has the prescription alone.</summary>
		private static string GetLabel(Patient patient,bool isOn) {
			DataCore.NonQ("UPDATE program SET Enabled="+(isOn ? "1" : "0")+" WHERE ProgName='PDMP'");
			DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgName='Bamboo'");
			Cache.Refresh(InvalidType.Programs);
			string text="";
			try {
				WindowRig.Run(() => {
					using FormRxManage formRxManage=new FormRxManage(patient);
					formRxManage.Shown+=(sender,e) => {
						Assert.AreEqual(1,WindowRig.Get<GridOD>(formRxManage,"gridMain").ListGridRows.Count);
						Label label=WindowRig.Get<Label>(formRxManage,"labelMonitoring");
						text=label.Visible ? label.Text : "";
						formRxManage.Close();
					};
					formRxManage.ShowDialog();
				},form => form is FormRxManage);
			}
			finally {
				DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgName='PDMP'");
				Cache.Refresh(InvalidType.Programs);
			}
			return text;
		}
	}
}
