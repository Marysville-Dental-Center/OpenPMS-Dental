// READS-TP, "The buttons": a new procedure is sent with only what was typed or chosen, and only to an API that says that it fills in the rest (the feature NewProcedureDefaults). No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class NewProcedureDefaultsTests {
		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ProcedureSaves.FuncIsDefaultsServedOverride=() => true;//as this suite has it (KeptDatabase.cs)
		}

		///<summary>An API that fills in nothing, or in another way, would store another provider or a fee of 0, and nobody would be told: so it is sent everything, as long as it does not say that it can.</summary>
		[TestMethod]
		public void ANewProcedure_LeavesNothing_ToAnApiThatDoesNotSayThatItFillsItIn() {
			SystemCapabilities Capabilities(string path,params string[] arrayFeatures) {
				SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
				SystemPart systemPart=new SystemPart { Name="core",Enabled=true };
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=path,Since="1.0",Operations=new List<string> { "createProcedures" },Features=arrayFeatures.ToList() });
				systemCapabilities.Parts.Add(systemPart);
				return systemCapabilities;
			}
			Assert.IsFalse(ProcedureSaves.IsDefaultsServed(null));
			Assert.IsFalse(ProcedureSaves.IsDefaultsServed(Capabilities("/procedurelogs",ProceduresArea.FeatureProceduresArea)));
			Assert.IsFalse(ProcedureSaves.IsDefaultsServed(Capabilities("/procedurecodes",ProcedureSaves.FeatureDefaults)));
			Assert.IsTrue(ProcedureSaves.IsDefaultsServed(Capabilities("/procedurelogs",ProceduresArea.FeatureProceduresArea,"NewProcedureDefaults")));
			ApiRouting.FuncIsRoutedOverride=x => true;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			Assert.IsTrue(ProcedureSaves.IsLeftToApi(ApiArea.Clinical));
			ProcedureSaves.FuncIsDefaultsServedOverride=() => false;
			foreach(ApiArea apiArea in new[] { ApiArea.Clinical,ApiArea.Appointments,ApiArea.TreatmentPlans }) {
				Assert.IsFalse(ProcedureSaves.IsLeftToApi(apiArea),apiArea.ToString());
			}
			ProcedureSaves.FuncIsDefaultsServedOverride=null;
			Assert.IsFalse(ProcedureSaves.IsLeftToApi(ApiArea.Clinical),"Nobody is signed in, so nothing is known.");
		}
	}
}
