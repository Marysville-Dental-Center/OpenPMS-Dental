// THE-SWITCH (docs/specs/api-reads.md, section 11): which areas can be saved and read through the OpenPMS API only together, that this release has none of the other choices, and that one with them does not start;
// and what a start without a database still asks of the practice. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReleaseCombinationsTests {
		private static readonly ApiArea[] _arrayBefore=new[] { ApiArea.Maintenance,ApiArea.Email,ApiArea.CommOptOut,ApiArea.Recalls,ApiArea.Statements,ApiArea.PatientMerge };
		private static readonly ApiArea[] _arrayTogether=new[] { ApiArea.SetupLists,ApiArea.Procedures,ApiArea.Patients,ApiArea.Appointments,ApiArea.InsuranceSetup,ApiArea.TreatmentPlans,ApiArea.Clinical };
		private static readonly ApiArea[] _arrayNone=Array.Empty<ApiArea>();
		private static readonly ApiArea[] _arraySaved=ReleaseCombinations.AreasSaved.ToArray();
		private static readonly ApiArea[] _arrayRead=ReleaseCombinations.AreasRead.ToArray();

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
		}

		#region The areas
		[TestMethod]
		public void ThisRelease_GoesTogether_AndTheStartAsks() {
			Assert.AreEqual("",ReleaseCombinations.GetProblem(ApiRouting.AreasOfRelease,ApiRouting.AreasReadOfRelease));
			Assert.AreEqual("",ReleaseCombinations.GetProblemOfRelease());
			string text=ApiAreaTests.ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs");
			int index=text.IndexOf("ReleaseCombinations.GetProblemOfRelease()",StringComparison.Ordinal);
			Assert.IsTrue(index>0 && index<text.IndexOf("StartWorkstation();",StringComparison.Ordinal),"Before the program asks the API or the database anything.");
		}

		[TestMethod]
		public void NothingMoved_AndEverything_GoTogether() {
			Assert.AreEqual("",ReleaseCombinations.GetProblem(_arrayNone,_arrayNone));
			Assert.AreEqual("",ReleaseCombinations.GetProblem(_arrayBefore,_arrayNone));
			Assert.AreEqual("",ReleaseCombinations.GetProblem(_arraySaved,_arrayNone));
			Assert.AreEqual("",ReleaseCombinations.GetProblem(_arraySaved,_arrayRead));
			CollectionAssert.AreEquivalent(Enum.GetValues<ApiArea>().Where(x => ApiRouting.GetReadOperationIds(x).Count>0).ToArray(),_arrayRead,"What has operations for reading is read.");
			CollectionAssert.AreEquivalent(Enum.GetValues<ApiArea>().Where(x => x!=ApiArea.Claims && ApiRouting.GetOperationIds(x).Count>0).ToArray(),_arraySaved,"What has operations for saving is saved.");
		}

		///<summary>The order in which they could go on one after the other.</summary>
		[TestMethod]
		public void StepByStep_EachStepGoesTogether() {
			List<ApiArea> listOn=_arrayBefore.ToList();
			foreach(ApiArea[] arrayAreas in new[] { new[] { ApiArea.TimeClock },new[] { ApiArea.Supplies },_arrayTogether,new[] { ApiArea.Preferences },new[] { ApiArea.TasksCommlog },new[] { ApiArea.Images },
				new[] { ApiArea.Ledger,ApiArea.Accounting },new[] { ApiArea.Security } })
			{
				listOn.AddRange(arrayAreas);
				Assert.AreEqual("",ReleaseCombinations.GetProblem(listOn,_arrayNone),"With "+string.Join(", ",arrayAreas));
			}
			CollectionAssert.AreEquivalent(_arraySaved,listOn);
		}

		[TestMethod]
		public void OneOfTheSevenWithoutAnother_DoesNotGo() {
			foreach(ApiArea apiAreaMissing in _arrayTogether) {
				string problem=ReleaseCombinations.GetProblem(_arraySaved.Where(x => x!=apiAreaMissing).ToArray(),_arrayNone);
				foreach(ApiArea apiArea in _arrayTogether.Where(x => x!=apiAreaMissing)) {
					StringAssert.Contains(problem,"("+apiArea+") through the OpenPMS API also needs the saves of: "+ApiRouting.GetAreaText(apiAreaMissing)+" ("+apiAreaMissing+").");
				}
			}
		}

		[DataTestMethod]
		[DataRow(ApiArea.Procedures,ApiArea.Statements)]
		[DataRow(ApiArea.Procedures,ApiArea.Supplies)]
		[DataRow(ApiArea.Ledger,ApiArea.Accounting)]
		[DataRow(ApiArea.Accounting,ApiArea.Ledger)]
		[DataRow(ApiArea.Ledger,ApiArea.Procedures)]
		[DataRow(ApiArea.TasksCommlog,ApiArea.Patients)]
		[DataRow(ApiArea.Images,ApiArea.Clinical)]
		[DataRow(ApiArea.Preferences,ApiArea.SetupLists)]
		[DataRow(ApiArea.Security,ApiArea.TimeClock)]
		public void Saves_NeedOthers(ApiArea apiArea,ApiArea apiAreaMissing) {
			StringAssert.Contains(ReleaseCombinations.GetProblem(_arraySaved.Where(x => x!=apiAreaMissing).ToArray(),_arrayNone),"("+apiArea+") through the OpenPMS API also needs the saves of: ");
			StringAssert.Contains(ReleaseCombinations.GetProblem(new[] { apiArea },_arrayNone),"("+apiAreaMissing+")");
		}

		///<summary>A screen that is read through the API and shows what a computer still writes itself grows old without a word; so does one from the database once the lists come from the API and the signals end.</summary>
		[TestMethod]
		public void Reads_NeedEverySave_AndEachOther() {
			foreach(ApiArea apiAreaMissing in _arraySaved) {
				StringAssert.Contains(ReleaseCombinations.GetProblem(_arraySaved.Where(x => x!=apiAreaMissing).ToArray(),_arrayRead),"Reading through the OpenPMS API also needs the saves of: "+ApiRouting.GetAreaText(apiAreaMissing));
			}
			foreach(ApiArea apiAreaMissing in _arrayRead) {
				StringAssert.EndsWith(ReleaseCombinations.GetProblem(_arraySaved,_arrayRead.Where(x => x!=apiAreaMissing).ToArray()),"Missing: "+ApiRouting.GetAreaText(apiAreaMissing)+" ("+apiAreaMissing+").");
			}
			Assert.AreNotEqual("",ReleaseCombinations.GetProblem(_arraySaved,new[] { ApiArea.ReferenceData }),"The lists alone.");
		}

		///<summary>The lists from the API have nobody's password: with passwords of the program, File > User Password would stop.</summary>
		[TestMethod]
		public void Reads_NeedTheSignInWithWindowsAccountsOnly() {
			Assert.AreEqual("",ReleaseCombinations.GetProblemOfSignIn(ApiRouting.AreasReadOfRelease,DomainLogin.IsWindowsAccountsOnlyOfRelease),"This release.");
			Assert.AreEqual("",ReleaseCombinations.GetProblemOfSignIn(_arrayNone,false),"As before.");
			Assert.AreEqual("",ReleaseCombinations.GetProblemOfSignIn(_arrayNone,true),"The sign-in alone, from the database.");
			Assert.AreEqual("",ReleaseCombinations.GetProblemOfSignIn(_arrayRead,true));
			StringAssert.Contains(ReleaseCombinations.GetProblemOfSignIn(_arrayRead,false),"needs the sign-in with Windows accounts only");
			StringAssert.Contains(ReleaseCombinations.GetProblemOfSignIn(new[] { ApiArea.ReferenceData },false),"needs the sign-in with Windows accounts only");
			string text=ApiAreaTests.ReadSource("OpenPmsDentalBusiness","Api","ReleaseCombinations.cs");
			StringAssert.Contains(text,"GetProblemOfSignIn(ApiRouting.AreasReadOfRelease,DomainLogin.IsWindowsAccountsOnlyOfRelease)","The start asks it too.");
		}

		[TestMethod]
		public void AnAreaThatTheBuildDoesNotDecide_IsNoAreaOfIt() {
			StringAssert.Contains(ReleaseCombinations.GetProblem(_arrayBefore.Append(ApiArea.Claims).ToArray(),_arrayNone),"Not for the build to decide, or nothing to save: the claims area (Claims).");
			StringAssert.Contains(ReleaseCombinations.GetProblem(_arraySaved,_arrayRead.Append(ApiArea.Preferences).ToArray()),"Nothing to read: ");
		}
		#endregion The areas

		#region The practice
		[TestMethod]
		public void Claims_AreNotTheProgramsAlone_OnceTheApiWritesTheirEstimates() {
			Assert.AreEqual("",ReleaseCombinations.GetProblemOfClaims(ClaimsAreaOwner.Program,_arrayBefore),"As today.");
			foreach(ApiArea apiArea in _arrayTogether) {
				StringAssert.Contains(ReleaseCombinations.GetProblemOfClaims(ClaimsAreaOwner.Program,new[] { apiArea }),"Legacy Open Dental claims",apiArea.ToString());
			}
			foreach(ClaimsAreaOwner? claimsAreaOwner in new ClaimsAreaOwner?[] { ClaimsAreaOwner.Api,ClaimsAreaOwner.ApiProgramSends,null }) {
				Assert.AreEqual("",ReleaseCombinations.GetProblemOfClaims(claimsAreaOwner,_arraySaved),claimsAreaOwner?.ToString()??"not read");
			}
		}

		[TestMethod]
		public void WithoutADatabase_CanadaHl7AndTheCardCompanies_AreAskedToo() {
			int countAsked=0;
			string Ask(bool isPublishing,string cultureName,ClaimsAreaOwner claimsAreaOwner,string hl7,out int exitCode,string cards="") {
				return StartWithoutDatabase.GetProblemOfPractice(isPublishing,cultureName,claimsAreaOwner,() => { countAsked++; return hl7; },() => { countAsked++; return cards; },out exitCode);
			}
			Assert.AreEqual("",Ask(false,"en-US",ClaimsAreaOwner.ApiProgramSends,"HL7",out int exitCode));
			Assert.AreEqual(0,exitCode);
			Assert.AreEqual(0,countAsked,"A release that is published already is not questioned, as with a database.");
			Assert.AreEqual("HL7",Ask(true,"en-US",ClaimsAreaOwner.Api,"HL7",out exitCode));
			Assert.AreEqual(Hl7InterfaceGuard.EXIT_CODE_UPDATE,exitCode);
			Assert.AreEqual("",Ask(false,"en-US",ClaimsAreaOwner.Api,"",out exitCode,"Cards."),"In use already: said beside, and the day goes on.");
			Assert.AreEqual("This version was not published. Cards. "+ReleaseCombinations.TextAfterSteps,Ask(true,"en-US",ClaimsAreaOwner.Api,"",out exitCode,"Cards."));
			Assert.AreEqual(StartWithoutDatabase.EXIT_CODE_CARDS,exitCode);
			Assert.AreEqual("",Ask(true,"en-US",ClaimsAreaOwner.Api,"",out exitCode));
			Assert.AreEqual(0,exitCode);
			Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotStarted,Ask(true,"fr-CA",ClaimsAreaOwner.ApiProgramSends,"HL7",out exitCode));
			Assert.AreEqual("",Ask(false,"fr-CA",ClaimsAreaOwner.Api,"",out exitCode),"Canada's claims by the API.");
			string text=ApiAreaTests.ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs");
			int index=text.IndexOf("CheckPracticeWithLists()",StringComparison.Ordinal);
			Assert.IsTrue(index>text.IndexOf("StartApiStreamSoon();",StringComparison.Ordinal) && index<text.IndexOf("PrefL.PublishAfterSignIn();",StringComparison.Ordinal),"Once the lists are here, and before the release is published.");
		}

		///<summary>Canada comes later: once this build takes every practice's claims to the API, the setting does not matter any more; before, nothing changes with it off.</summary>
		[TestMethod]
		public void Canada_DoesNotStart_WheneverTheApiKeepsTheClaims() {
			IReadOnlyList<ApiArea>? listAreasOld=ApiRouting.AreasInThisBuildOverride;
			string Ask(ClaimsAreaOwner? claimsAreaOwner,string cultureName) {
				return ClaimsLegacySetting.GetCanadaRefusal(claimsAreaOwner,cultureName);
			}
			try {
				foreach((ApiArea[] arrayAreas,bool isKept) in new[] { (_arrayNone,false),(_arrayBefore,false),(new[] { ApiArea.InsuranceSetup },true),(_arraySaved,true) }) {
					ApiRouting.AreasInThisBuildOverride=arrayAreas;
					Assert.AreEqual(isKept,ReleaseCombinations.IsClaimsTheApis());
					foreach(string cultureName in new[] { "en-CA","fr-CA" }) {
						Assert.AreEqual(isKept ? ClaimsLegacySetting.TextCanadaNotStarted : "",Ask(ClaimsAreaOwner.Api,cultureName),"Legacy Open Dental claims off.");
						Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotStarted,Ask(ClaimsAreaOwner.ApiProgramSends,cultureName),"On, and the API keeps the claims.");
						Assert.AreEqual("",Ask(ClaimsAreaOwner.Program,cultureName),"An update that is not finished has its own words (GetProblemOfClaims).");
						Assert.AreEqual("",Ask(null,cultureName),"Not read: each send is refused.");
					}
					Assert.AreEqual("",Ask(ClaimsAreaOwner.Api,"en-US"));
					string problem=StartWithoutDatabase.GetProblemOfPractice(false,"fr-CA",ClaimsAreaOwner.Api,() => "HL7",() => "",out int exitCode);
					Assert.AreEqual((isKept ? ClaimsLegacySetting.TextCanadaNotStarted : "",0),(problem,exitCode));
				}
				foreach(string text in new[] { ClaimsLegacySetting.TextCanadaNotStarted,ClaimsLegacySetting.TextCanadaNotInstalled,ClaimsLegacySetting.TextCanadaNotAdopted }) {
					StringAssert.Contains(text,"does not start on a computer set to Canada with this OpenPMS API: it keeps the claims, and it does not take Canada's. Either it needs a newer version, or claims to Canada are not turned on in it.");
				}
			}
			finally {
				ApiRouting.AreasInThisBuildOverride=listAreasOld;
			}
		}

		///<summary>The program starts without a database only when the lists come from the API: any other read alone would leave it without them.</summary>
		[TestMethod]
		public void WithoutADatabase_OnlyWithTheLists() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			Assert.IsFalse(StartWithoutDatabase.IsOn);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			Assert.IsTrue(StartWithoutDatabase.IsOn);
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(StartWithoutDatabase.IsOn);
			Assert.IsFalse(ApiRouting.IsReadOn(),"A test that says that nothing is read has nothing read, whatever the release does.");
		}
		#endregion The practice
	}
}
