// Edit Appointment: a procedure that is added after another clinic was chosen in the window has that clinic and its fee, also before Save, and Save gives the clinic to the procedures that were there. Through the OpenPMS API:
// OpenPmsApiTests.AppointmentEditTests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class ClinicOfAppointmentProcsTests {
		private const string CODE_THERE="BPCL1";
		private const string CODE_QUICK="BPCL2";
		private const string CODE_TYPE="BPCL3";

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			//AdjustmentTypeDeny takes a right away.
			BPayDb.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny && !GroupPermissions.IsReserved(x)).ToArray());
			PrefT.UpdateBool(PrefName.EasyNoClinics,false);
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
		}

		///<summary>Code, clinic, fee and whether it is on the appointment, by code.</summary>
		private static string GetStored(long patNum,long clinicNumBefore,long clinicNumShown) {
			string GetClinic(string clinicNum) => clinicNum==clinicNumBefore.ToString() ? "before" : clinicNum==clinicNumShown.ToString() ? "shown" : clinicNum;
			return string.Join(", ",Procedures.Refresh(patNum).OrderBy(x => ProcedureCodes.GetStringProcCode(x.CodeNum),StringComparer.Ordinal)
				.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)+" "+GetClinic(x.ClinicNum.ToString())+" "+x.ProcFee.ToString("0")+(x.AptNum==0 ? "" : " attached")));
		}

		[TestMethod]
		public void ProceduresAdded_HaveTheClinicThatTheWindowShows_AndItsFee_AndSaveGivesItToTheOthers() {
			long clinicNumBefore=ClinicT.CreateClinic("Example Clinic 1").ClinicNum;
			long clinicNumShown=ClinicT.CreateClinic("Example Clinic 2").ClinicNum;
			Clinics.RefreshCache();
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"ClinicOfAppointmentProcs",isGlobal:false);
			foreach(string procCode in new[] { CODE_THERE,CODE_QUICK,CODE_TYPE }) {
				ProcedureCodeT.CreateProcCode(procCode);
			}
			Cache.Refresh(InvalidType.ProcCodes);
			foreach(string procCode in new[] { CODE_THERE,CODE_QUICK,CODE_TYPE }) {
				long codeNum=ProcedureCodes.GetCodeNum(procCode);
				FeeT.CreateFee(feeSchedNum,codeNum,100);
				FeeT.CreateFee(feeSchedNum,codeNum,110,clinicNumBefore);
				FeeT.CreateFee(feeSchedNum,codeNum,130,clinicNumShown);
			}
			long provNum=ProviderT.CreateProvider("BPCL",feeSchedNum:feeSchedNum);
			AppointmentType appointmentType=AppointmentTypeT.CreateAppointmentType("Example visit",codeStr:CODE_THERE+","+CODE_QUICK+","+CODE_TYPE);
			Patient patient=PatientT.CreatePatient("ClinicOfProcs",priProvNum:provNum,clinicNum:clinicNumBefore,lName:"Bpay",fName:"SyntheticClinicOfProcs");
			Operatory operatory=OperatoryT.CreateOperatory("BPCL","Example");
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(2).AddHours(9),operatory.OperatoryNum,provNum,clinicNum:clinicNumBefore);
			ProcedureT.CreateProcedure(patient,CODE_THERE,ProcStat.TP,"",110,DateTime.Today,provNum:provNum,aptNum:appointment.AptNum,clinicNum:clinicNumBefore);
			string storedAfterAdding="";
			LedgerWindowRig.Run(() => {
				FormApptEdit form=new FormApptEdit(appointment.AptNum);
				LedgerWindowRig.WithOpen(form,() => {
					LedgerWindowRig.Get<ComboBoxClinicPicker>(form,"comboClinic").ClinicNumSelected=clinicNumShown;
					LedgerWindowRig.Call(form,"ComboClinic_SelectionChangeCommitted");
					LedgerWindowRig.Set(form,"_isClickLocked",false);
					LedgerWindowRig.Set(form,"_listDefsApptProcsQuickAdd",new List<Def> { new Def { ItemName="Example",ItemValue=CODE_QUICK } });
					OpenPmsDental.UI.ListBox listBox=LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listQuickAdd");
					listBox.Items.Clear();
					listBox.Items.Add("Example");
					LedgerWindowRig.Call(form,"listQuickAdd_MouseDown",null,new MouseEventArgs(MouseButtons.Left,1,5,8,0));
					LedgerWindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboApptType").SetSelectedKey<AppointmentType>(appointmentType.AppointmentTypeNum,x => x.AppointmentTypeNum,x => "");
					LedgerWindowRig.Call(form,"comboApptType_SelectionChangeCommitted");
					storedAfterAdding=GetStored(patient.PatNum,clinicNumBefore,clinicNumShown);
					LedgerWindowRig.Call(form,"butSave_Click");
				});
			},x => x.Contains("&Yes") ? DialogResult.Yes : DialogResult.OK);
			Assert.AreEqual(CODE_THERE+" before 110 attached, "+CODE_QUICK+" shown 130, "+CODE_TYPE+" shown 130",storedAfterAdding);
			//The provider is the same, so Save asks about no fee: what was there keeps its own.
			Assert.AreEqual(CODE_THERE+" shown 110 attached, "+CODE_QUICK+" shown 130 attached, "+CODE_TYPE+" shown 130 attached",GetStored(patient.PatNum,clinicNumBefore,clinicNumShown));
		}
	}
}
