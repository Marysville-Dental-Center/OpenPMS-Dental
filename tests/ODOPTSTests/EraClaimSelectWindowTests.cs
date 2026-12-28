// Select Claim of an ERA (docs/port-notes/B-ERA.md): a claim matches by its fee only when the amounts are equal. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Claim=OpenPmsDentalBusiness.Claim;

namespace ODOPTSTests {
	[TestClass]
	public class EraClaimSelectWindowTests {
		private readonly List<long> _listClaimNums=new List<long>();

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-ERA",null,AccessRig.NewGroup(EnumPermType.ClaimView));
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_listClaimNums.Count>0) {
				string claimNums=string.Join(",",_listClaimNums);
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum IN("+claimNums+")");
				DataCore.NonQ("DELETE FROM claim WHERE ClaimNum IN("+claimNums+")");
			}
		}

		///<summary>The fee of the ERA was looked for in the text of the claim's, so 100 fit 1100.00 too. Two claims were marked then, and none was selected.</summary>
		[TestMethod]
		[DataRow("100","100.00")]
		[DataRow("100.5","100.50")]
		[DataRow("100.004","100.00")]
		[DataRow("0","")]
		[DataRow("","100.00 100.50 1100.00")]
		public void AClaimIsMarked_WhenItsFeeIsEqual(string feeInBox,string feesMarked) {
			Patient patient=PatientT.CreatePatient("Erafee");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Mutual");
			Claim claim=ClaimT.CreateClaim(new List<Procedure> { ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50) },insuranceInfo);
			_listClaimNums.Add(claim.ClaimNum);
			foreach(double fee in new[] { 100,100.5,1100 }) {
				Claim claimCopy=claim.Copy();
				claimCopy.ClaimNum=0;
				claimCopy.ClaimFee=fee;
				Claims.Insert(claimCopy);
				_listClaimNums.Add(claimCopy.ClaimNum);
			}
			DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			DataCore.NonQ("DELETE FROM claim WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			Hx835_Claim hx835_Claim=new Hx835_Claim { ClaimFee=100,DateServiceStart=claim.DateService,DateServiceEnd=claim.DateService,ListProcs=new List<Hx835_Proc>() };
			AccessRig.Run(() => {
				using FormEtrans835ClaimSelect formEtrans835ClaimSelect=new FormEtrans835ClaimSelect(patient.PatNum,hx835_Claim) {
					StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false
				};
				formEtrans835ClaimSelect.ShowDialog();
			},null,form => {
				AccessRig.Get<ValidDouble>(form,"textClaimFee").Text=feeInBox;
				AccessRig.Call(form,"HighlightRows");
				List<GridRow> listGridRows=AccessRig.Get<GridOD>(form,"gridClaims").ListGridRows.Cast<GridRow>().ToList();
				Assert.AreEqual(3,listGridRows.Count);
				Assert.AreEqual(feesMarked,string.Join(" ",listGridRows.Where(x => x.Bold).Select(x => ((Claim)x.Tag).ClaimFee).OrderBy(x => x).Select(x => x.ToStringNetFx("f2"))));
			});
		}
	}
}
