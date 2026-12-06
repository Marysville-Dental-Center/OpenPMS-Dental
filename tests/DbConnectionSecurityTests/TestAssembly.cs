// CA-GPO: every test of this assembly starts with no Group Policy root certificates, whatever the computer it runs on has, so a test of a
// missing office CA means what it says; OfficeCaGroupPolicyTests gives synthetic ones and sets this back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class TestAssembly {
		[AssemblyInitialize]
		public static void AssemblyInitialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();
			SetGroupPolicyRoots();
		}

		///<summary>The Group Policy roots the code under test sees: copies of arrayRoots (none: no roots). Each read gets new copies, which the
		///reader disposes.</summary>
		public static void SetGroupPolicyRoots(params X509Certificate2[] arrayRoots) {
			List<byte[]> listRaw=arrayRoots.Select(x => x.RawData).ToList();
			OfficeCaGroupPolicy.FuncRootsForTests=() => listRaw.Select(x => X509CertificateLoader.LoadCertificate(x)).ToList();
		}

		///<summary>The computer's own Group Policy store, for the one test that reads it.</summary>
		public static void UseTheComputersGroupPolicyStore() {
			OfficeCaGroupPolicy.FuncRootsForTests=null;
		}
	}
}
