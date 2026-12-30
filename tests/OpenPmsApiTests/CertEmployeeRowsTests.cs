// READS-SETUP (docs/port-notes/READS-SETUP.md): who has which certification, through the OpenPMS API's plain rows, against the fake API's rows. That both ways give the same rows is the trial's
// (tests/ApiTrialTests/Reads/SetupReads.cs). No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using CertEmployee=OpenPmsDentalBusiness.CertEmployee;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CertEmployeeRowsTests {
		private PlainRowsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.SetupLists);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		[TestMethod]
		public void ByCertification_ByEmployee_AndOne() {
			long Add(long certNum,long employeeNum) => _kit.Add<CertEmployee>(new JsonObject { ["CertNum"]=certNum,["EmployeeNum"]=employeeNum,["DateCompleted"]="2026-12-01" });
			long certEmployeeNum=Add(4,7);
			long certEmployeeNumOther=Add(4,8);
			long certEmployeeNumOfOther=Add(5,8);
			CollectionAssert.AreEqual(new[] { certEmployeeNum,certEmployeeNumOther },CertEmployees.GetAllForCert(4).Select(x => x.CertEmployeeNum).ToList());
			CollectionAssert.AreEqual(new[] { certEmployeeNumOther,certEmployeeNumOfOther },CertEmployees.GetAllForEmployee(8).Select(x => x.CertEmployeeNum).ToList());
			Assert.AreEqual(certEmployeeNumOther,CertEmployees.GetOne(4,8).CertEmployeeNum);
			Assert.IsNull(CertEmployees.GetOne(5,7));
			Assert.AreEqual(3,CertEmployees.GetAll().Count);
			Assert.AreEqual(5,_kit.TakeRequests().Count);
			Assert.AreEqual(0,CertEmployees.GetAllForCert(0).Count,"A new certification.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
	}
}
