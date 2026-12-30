// HL7-GUARD (docs/specs/api-hl7.md, section 5, step 1): when HL7 messages stop because this build saves what they write through the OpenPMS API, in what words, and
// that nothing changes, and nothing is asked, in a build without such an area. No database and no person; the API is the fake one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class Hl7InterfaceGuardTests {
		private static readonly Hl7Exchange[] _arrayExchanges=Enum.GetValues<Hl7Exchange>();

		[TestInitialize]
		public void TestInitialize() {
			ApiRouting.FuncIsRoutedOverride=null;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
		}

		private static void SwitchOn(params ApiArea[] arrayAreas) {
			ApiRouting.FuncIsRoutedOverride=x => arrayAreas.Contains(x);
		}

		private static SystemCapabilities Capabilities(params Hl7Exchange[] arrayExchanges) {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="core",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=Hl7InterfaceGuard.ResourcePath,Since="1.0",Operations=new List<string>(),
				Features=arrayExchanges.Select(Hl7InterfaceGuard.GetFeature).ToList() });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		private static SystemCapabilities? NotAsked() {
			throw new AssertFailedException("The API was asked.");
		}

		[TestMethod]
		public void ThisBuild_NoAreaOfTheMessagesIsSwitchedOn_NothingStopsAndNothingIsAsked() {
			//The release that adds such an area to AreasInThisBuild changes this test, knowingly (docs/specs/api-hl7.md, section 5).
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonServiceStops());
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => throw new AssertFailedException("The practice's setup was read."),NotAsked));
			foreach(Hl7Exchange hl7Exchange in _arrayExchanges) {
				Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToEnable(hl7Exchange,NotAsked),hl7Exchange.ToString());
				Hl7InterfaceGuard.CheckMayWrite(hl7Exchange);
			}
		}

		[TestMethod]
		public void EveryArea_SaysWhichMessagesWriteIt() {
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>()) {
				Assert.IsNotNull(Hl7InterfaceGuard.GetWriters(apiArea),apiArea.ToString());//throws for an area nobody decided
			}
			foreach(ApiArea apiArea in new[] { ApiArea.SetupLists,ApiArea.Patients,ApiArea.Appointments,ApiArea.Procedures,ApiArea.Clinical,ApiArea.Images }) {
				SwitchOn(apiArea);
				Assert.AreNotEqual("",Hl7InterfaceGuard.GetReasonServiceStops(),apiArea.ToString());
			}
			SwitchOn(ApiArea.InsuranceSetup,ApiArea.TreatmentPlans,ApiArea.Recalls,ApiArea.Preferences,ApiArea.TasksCommlog);
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonServiceStops(),"The messages write nothing there.");
			Assert.AreEqual(3,_arrayExchanges.Select(Hl7InterfaceGuard.GetFeature).Distinct().Count(),"Served one by one (steps 4 to 6).");
		}

		[TestMethod]
		public void Service_SaysWhyItStops_AndThatNothingWasTouched() {
			SwitchOn(ApiArea.Patients,ApiArea.Appointments);
			string reason=Hl7InterfaceGuard.GetReasonServiceStops();
			StringAssert.StartsWith(reason,"The HL7 service does not run with this version: patients and families and appointments and schedules are saved through the OpenPMS API");
			StringAssert.Contains(reason,"No message was taken or sent; the files, the connections and the messages waiting to be sent are as they were.");
			StringAssert.Contains(reason,"Hl7Interface");
		}

		[TestMethod]
		public void Readers_StopBeforeTheFirstRow() {
			//The suite has no database, and there is no message: were the readers to go on, they would fail in another way.
			SwitchOn(ApiArea.Patients);
			foreach(Action action in new Action[] { () => MessageParser.Process(null,false),() => EcwADT.ProcessMessage(null,false,false),() => EcwSIU.ProcessMessage(null,false) }) {
				InvalidOperationException ex=Assert.ThrowsExactly<InvalidOperationException>(action);
				StringAssert.Contains(ex.Message,"patients and families are saved through the OpenPMS API");
			}
			SwitchOn(ApiArea.Clinical);
			Assert.ThrowsExactly<InvalidOperationException>(() => MessageParser.Process(null,false));
			Hl7InterfaceGuard.CheckMayWrite(Hl7Exchange.EcwOlder);//writes nothing of it
		}

		[TestMethod]
		public void Enabling_IsRefused_UntilTheApiExchangesThoseMessages() {
			SwitchOn(ApiArea.Patients);
			string reason=Hl7InterfaceGuard.GetReasonNotToEnable(Hl7Exchange.Definition,() => Capabilities());
			Assert.AreEqual("This cannot be turned on. This version saves patients and families through the OpenPMS API, so the messages with the other program must go through it too. "
				+"The OpenPMS API of this practice does not exchange them yet. Ask the administrator to update it once a version that does is out.",reason);
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToEnable(Hl7Exchange.Definition,() => Capabilities(Hl7Exchange.Definition)));
			Assert.AreEqual(reason,Hl7InterfaceGuard.GetReasonNotToEnable(Hl7Exchange.EcwOlder,() => Capabilities(Hl7Exchange.Definition)),"The older formats have a feature of their own.");
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToEnable(Hl7Exchange.MedLab,NotAsked),"Lab results write no patient.");
		}

		[TestMethod]
		public void Enabling_IsRefused_WhenTheApiDoesNotSay() {
			SwitchOn(ApiArea.Appointments);
			StringAssert.EndsWith(Hl7InterfaceGuard.GetReasonNotToEnable(Hl7Exchange.Definition,() => null),
				"The OpenPMS API could not be asked whether it exchanges them. Ask the administrator to check it, then try again.");
			StringAssert.Contains(Hl7InterfaceGuard.GetReasonNotToEnable(Hl7Exchange.Definition,() => throw new ApiUnavailableException("getCapabilities","It is not answering.")),
				"could not be asked whether it exchanges them (It is not answering). Ask");
		}

		[TestMethod]
		public void Update_StopsOnlyAtAPracticeThatExchangesWhatMoved() {
			SwitchOn(ApiArea.Patients,ApiArea.Appointments);
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => new List<Hl7Exchange>(),NotAsked),"Without HL7 nothing is asked.");
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => new List<Hl7Exchange> { Hl7Exchange.MedLab },NotAsked));
			List<Hl7Exchange> listExchanges=new List<Hl7Exchange> { Hl7Exchange.Definition,Hl7Exchange.MedLab };
			string reason=Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => listExchanges,() => Capabilities());
			StringAssert.StartsWith(reason,"This version is not installed yet, and nothing was changed. This practice exchanges messages with another program (HL7), and this version saves "
				+"patients and families and appointments and schedules through the OpenPMS API");
			StringAssert.EndsWith(reason,"Keep working with the version you had until then.");
			string reasonAfterSteps=Hl7InterfaceGuard.GetReasonNotToUpdate(true,() => listExchanges,() => Capabilities());
			StringAssert.StartsWith(reasonAfterSteps,"This version was not published. This practice exchanges messages with another program (HL7), and this version saves ");
			StringAssert.EndsWith(reasonAfterSteps,ReleaseCombinations.TextAfterSteps,"The version before does not open this database any more.");
			Assert.IsFalse(reasonAfterSteps.Contains("nothing was changed") || reasonAfterSteps.Contains("Keep working"),reasonAfterSteps);
			string reasonAdopt=Hl7InterfaceGuard.GetReasonNotToAdopt(() => listExchanges,() => Capabilities());
			StringAssert.StartsWith(reasonAdopt,"This copy can't be adopted yet, and nothing was changed. This practice exchanges messages with another program (HL7), and this version saves ");
			StringAssert.EndsWith(reasonAdopt,"Until then the practice stays with Open Dental.");
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToAdopt(() => listExchanges,() => Capabilities(Hl7Exchange.Definition)));
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToAdopt(() => new List<Hl7Exchange>(),NotAsked));
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => listExchanges,() => Capabilities(Hl7Exchange.Definition)));
			Assert.AreNotEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => new List<Hl7Exchange> { Hl7Exchange.EcwOlder },() => Capabilities(Hl7Exchange.Definition)));
			Assert.AreNotEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => listExchanges,() => null),"Not known: not installed on a guess.");
		}

		[TestMethod]
		public void BeforeSignIn_TheApiIsAskedByCertificateAlone() {
			SwitchOn(ApiArea.Patients);
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			SystemCapabilities? systemCapabilities=Hl7InterfaceGuard.ReadCapabilitiesBeforeSignIn(apiTransport);
			Assert.AreEqual(0,systemCapabilities!.Parts.Count,"An API that wants a sign-in for it (401) is one from before the feature.");
			List<Hl7Exchange> listExchanges=new List<Hl7Exchange> { Hl7Exchange.Definition };
			StringAssert.Contains(Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => listExchanges,() => Hl7InterfaceGuard.ReadCapabilitiesBeforeSignIn(apiTransport)),"does not exchange them yet");
			fakeApiServer.CapabilitiesWithoutToken=Capabilities(Hl7Exchange.Definition);
			Assert.AreEqual("",Hl7InterfaceGuard.GetReasonNotToUpdate(false,() => listExchanges,() => Hl7InterfaceGuard.ReadCapabilitiesBeforeSignIn(apiTransport)));
		}
	}
}
