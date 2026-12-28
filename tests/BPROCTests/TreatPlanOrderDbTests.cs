// The Treatment Plan module's list for Edit Procedure's loop and for Update Fees goes by the practice's preference TreatPlanSortByTooth, not by the
// Sort tab, which only moves the rows (owner, 2026-12-27). The module is built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class TreatPlanOrderDbTests {
		private bool _isPreferenceBefore;
		private bool _isTabBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_isPreferenceBefore=PrefC.GetBool(PrefName.TreatPlanSortByTooth);
			_isTabBefore=PrefC.IsTreatPlanSortByTooth;
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason==null) {
				Prefs.UpdateBool(PrefName.TreatPlanSortByTooth,_isPreferenceBefore);
				PrefC.IsTreatPlanSortByTooth=_isTabBefore;
			}
		}

		[DataTestMethod]
		[DataRow(true,false,"3,14")]
		[DataRow(false,true,"14,3")]
		public void TheListForEstimatesFollowsThePreference(bool isPreferenceByTooth,bool isTabByTooth,string teethExpected) {
			Patient patient=PatientT.CreatePatient("PlanOrder");
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"14",100);
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",100);
			Prefs.UpdateBool(PrefName.TreatPlanSortByTooth,isPreferenceByTooth);
			PrefC.IsTreatPlanSortByTooth=isTabByTooth;
			string teeth="";
			WindowRig.Run(() => {
				using ControlTreat controlTreat=new ControlTreat();
				controlTreat.PatientCur=patient;
				WindowRig.Set(controlTreat,"_tpModuleData",new TPModuleData());
				typeof(ControlTreat).GetMethod("FillPlans",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(controlTreat,new object[] { true });
				teeth=string.Join(",",WindowRig.Get<List<Procedure>>(controlTreat,"_listProceduresTP").Select(x => x.ToothNum));
			});
			Assert.AreEqual(teethExpected,teeth);
		}
	}
}
