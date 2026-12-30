// READS-MAIN (docs/port-notes/READS-SIGNALS.md): going from a task to a patient who no longer exists. It ended in an error, with the main window half on that patient. On a scratch database. Synthetic
// data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class GoToGoneDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[TestMethod]
		public void GoToAPatientWhoIsGone_SaysSo_AndTheWindowStaysOnItsPatient() {
			bool isUnitTestWas=ODBuild.IsUnitTest;
			long patNumWas=FormOpenDental.PatNumCur;
			ODBuild.IsUnitTest=false;//the message is shown, and closed by WindowRig
			try {
				List<string> listMessages=WindowRig.Run(() => {
					FormOpenDental formOpenDental=(FormOpenDental)RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
					typeof(FormOpenDental).GetMethod("TaskGoTo",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formOpenDental,new object[] { TaskObjectType.Patient,987654321L });
				});
				StringAssert.Contains(listMessages.Single(),"The patient no longer exists.");
				Assert.AreEqual(patNumWas,FormOpenDental.PatNumCur);
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestWas;
			}
		}
	}
}
