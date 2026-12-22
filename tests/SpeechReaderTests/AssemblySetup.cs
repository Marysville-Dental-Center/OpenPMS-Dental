// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

//No database and no shared files.
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]

namespace SpeechReaderTests {
	[TestClass]
	public static class AssemblySetup {
		///<summary>Unit-test mode, so no Logger folder is written beside the test assembly.</summary>
		[AssemblyInitialize]
		public static void Initialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();//the code pages first, as the program registers them (tests\Shared\TestCodePages.cs)
			ODBuild.IsUnitTest=true;
			//Once for all classes, which run side by side: the Perio Chart's grid shows tooth numbers in the practice's numbering and the name of its recession row by
			//preference, and the Procedure constructor reads its diagnosis code version.
			Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(new[] { PrefName.UseInternationalToothNumbers,PrefName.DxIcdVersion }
				.Select((x,i) => new Pref { PrefNum=i+1,PrefName=x.ToString(),ValueString="0" }).ToList()));
		}
	}
}
