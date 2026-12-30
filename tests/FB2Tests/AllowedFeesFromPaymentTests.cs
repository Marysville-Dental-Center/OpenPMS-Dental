// Allowed fees saved with an insurance payment (docs/specs/api-insurance-setup.md, section 9, 75): only what somebody typed or an ERA told as allowed for a procedure goes into the plan's allowed fee schedule, on the
// scratch database (Fb2Db). A transfer's 0.00 and the negative amounts of an ERA that takes a payment back were saved too. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class AllowedFeesFromPaymentTests {
		private const string QUESTION="Save the allowed amounts to the allowed fee schedule?";

		///<summary>What was asked, and the schedule's fee of the procedure afterwards. arrayRows: the rows of the payment in their order, all of the one procedure.</summary>
		private static (int CountAsked,double? Fee) Save(double? feeBefore,params (double Allowed,bool IsTransfer,bool IsTotal)[] arrayRows) {
			int countAsked=0;
			double? feeAfter=null;
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Fb2Db.LogInWith(EnumPermType.FeeSchedEdit);
				string suffix=Guid.NewGuid().ToString("N").Substring(0,6);
				long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.OutNetwork,"Allowed "+suffix);
				ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("T"+suffix.Substring(0,4));
				Patient patient=PatientT.CreatePatient(suffix);
				Procedure procedure=ProcedureT.CreateProcedure(patient,procedureCode.ProcCode,ProcStat.C,"",200);
				InsPlan insPlan=new InsPlan { PlanNum=900000000+patient.PatNum,AllowedFeeSched=feeSchedNum };
				if(feeBefore!=null) {
					FeeT.CreateFee(feeSchedNum,procedureCode.CodeNum,feeBefore.Value);
				}
				List<ClaimProc> listClaimProcs=arrayRows.Select(x => new ClaimProc { PlanNum=insPlan.PlanNum,PatNum=patient.PatNum,ProcNum=x.IsTotal ? 0 : procedure.ProcNum,
					Status=x.IsTransfer ? ClaimProcStatus.Supplemental : ClaimProcStatus.Received,IsTransfer=x.IsTransfer,AllowedOverride=x.Allowed }).ToList();
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=false;//the real message boxes
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					FormUiMessageBox? formUiMessageBox=Application.OpenForms.OfType<FormUiMessageBox>().LastOrDefault();
					if(formUiMessageBox==null) {
						return;
					}
					countAsked+=(formUiMessageBox.AccessibleDescription??"").Contains(QUESTION) ? 1 : 100;
					formUiMessageBox.Controls.OfType<System.Windows.Forms.Button>().First().PerformClick();//Yes
				};
				timer.Start();
				try {
					FeeL.SaveAllowedFeesFromClaimPayment(listClaimProcs,new List<InsPlan> { insPlan });
				}
				finally {
					timer.Stop();
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
				string? amount=Fb2Db.Scalar("SELECT Amount FROM fee WHERE FeeSched="+feeSchedNum+" AND CodeNum="+procedureCode.CodeNum);
				feeAfter=amount==null ? (double?)null : double.Parse(amount,System.Globalization.CultureInfo.InvariantCulture);
			});
			return (countAsked,feeAfter);
		}

		[TestMethod]
		public void TransferBeforeOrAfterThePayment_LeavesThePaymentsAllowedFee() {
			Assert.AreEqual((1,(double?)500),Save(800,(0,true,false),(500,false,false)));
			Assert.AreEqual((1,(double?)500),Save(800,(500,false,false),(0,true,false)));
		}

		[TestMethod]
		public void TransferOrTakenBackPaymentOrTotal_Alone_AsksNothingAndSavesNothing() {
			Assert.AreEqual((0,(double?)800),Save(800,(0,true,false)));
			Assert.AreEqual((0,(double?)800),Save(800,(-400,false,false)));
			Assert.AreEqual((0,(double?)null),Save(null,(-400,false,false),(0,true,false),(100,false,true),(-1,false,false)));
		}

		///<summary>A procedure that the payer denies has an allowed amount of 0.00, which is saved.</summary>
		[TestMethod]
		public void AmountOfAProcedure_IsSaved_ZeroToo() {
			Assert.AreEqual((1,(double?)0),Save(800,(0,false,false)));
			Assert.AreEqual((1,(double?)150),Save(null,(150,false,false),(-1,false,false)));
		}
	}
}
