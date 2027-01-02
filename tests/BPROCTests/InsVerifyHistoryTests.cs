// PARITY-WEB (docs/specs/parity-web.md, section 5): the history of a verification, opened from a row of the Insurance Verification List. On a scratch database. Synthetic data only.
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
using Crud=OpenPmsDentalBusiness.Crud;

namespace BPROCTests {
	[TestClass]
	public class InsVerifyHistoryTests {
		[TestMethod]
		public void History_HasTheCoverageAndThePlan_TheNewestFirst_AndNoOthers() {
			ProcDb.Begin();
			Userod userod=Userods.GetFirstOrDefault(x => !x.IsHidden);
			void Add(long insVerifyNum,VerifyTypes verifyTypes,int day,string note) {
				Crud.InsVerifyHistCrud.Insert(new InsVerifyHist { InsVerifyNum=insVerifyNum,VerifyType=verifyTypes,DateLastVerified=new DateTime(2026,12,day),VerifyUserNum=userod.UserNum,Note=note,SecurityHash="" });
			}
			Add(900001,VerifyTypes.PatientEnrollment,3,"First call");
			Add(900002,VerifyTypes.InsuranceBenefit,9,"Limits changed");
			Add(900001,VerifyTypes.PatientEnrollment,15,"Still covered");
			Add(900003,VerifyTypes.PatientEnrollment,16,"Somebody else's");
			InsVerifyGridObject insVerifyGridObject=new InsVerifyGridObject { InsVerifyPat=new InsVerify { InsVerifyNum=900001,PatientName="Sample, Jane",CarrierName="Example Dental" },InsVerifyPlan=new InsVerify { InsVerifyNum=900002 } };
			WindowRig.Run(() => {
				using FormInsVerifyHistory formInsVerifyHistory=new FormInsVerifyHistory(insVerifyGridObject);
				Assert.AreNotEqual(IntPtr.Zero,formInsVerifyHistory.Handle);
				WindowRig.Call(formInsVerifyHistory,"FormInsVerifyHistory_Load");
				GridOD grid=WindowRig.Get<GridOD>(formInsVerifyHistory,"gridMain");
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
				while(grid.ListGridRows.Count==0 && DateTime.Now<dateTimeEnd) {//it is read in the background
					Application.DoEvents();
					System.Threading.Thread.Sleep(5);
				}
				Assert.AreEqual("Verification History - Sample, Jane, Example Dental",formInsVerifyHistory.Text);
				Assert.AreEqual("12/15/2026 Patient Eligibility "+userod.UserName+" Still covered|12/9/2026 Insurance Benefits "+userod.UserName+" Limits changed|12/3/2026 Patient Eligibility "+userod.UserName+" First call",
					string.Join("|",grid.ListGridRows.Select(x => string.Join(" ",new[] { 0,1,2,5 }.Select(y => x.Cells[y].Text)))));
				Assert.AreEqual("The server doesn't read from the payers by itself.",WindowRig.Get<Label>(formInsVerifyHistory,"labelPayer").Text);
			});
		}
	}
}
