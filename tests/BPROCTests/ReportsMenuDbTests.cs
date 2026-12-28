// Reports > Standard Favorites: the entries of Production and Income ask the same as in Reports > Standard. Windows are opened and closed by the test. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ReportsMenuDbTests {
		private Userod _userodWas=null!;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodWas=Security.CurUser;
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_userodWas!=null) {
				Security.CurUser=_userodWas;
			}
		}

		///<summary>Opens Production and Income, More Options, as Reports > Standard Favorites does: the names of the windows that opened, and the texts of the message boxes.</summary>
		private static string OpenFromMenu(long provNum,bool isAllProviders) {
			long userGroupNum=UserGroupT.CreateUserGroup("Reports "+Guid.NewGuid().ToString("N").Substring(0,8));
			if(isAllProviders) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ReportProdIncAllProviders });
			}
			GroupPermissions.RefreshCache();
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			userod.ProvNum=provNum;
			Security.CurUser=userod;
			DisplayReport displayReport=DisplayReports.GetByInternalName("ODMoreOptions");
			Assert.AreEqual(DisplayReportCategory.ProdInc,displayReport.Category);
			List<string> listWindows=new List<string>();
			List<string> listTexts=WindowRig.Run(() => FormReportsMore.OpenReportHelper(displayReport,DateTime.Today,doValidatePerm:false),form => {
				listWindows.Add(form.GetType().Name);
				return false;
			});
			Assert.AreEqual(1,listWindows.Count,string.Join(" | ",listTexts));
			return listWindows[0]==nameof(FormRpProdInc) ? "opened" : listTexts[0].Contains("needs to be a provider") ? "asks" : listTexts[0];
		}

		[TestMethod]
		public void ProductionAndIncome_AsksTheSameAsInTheWindow() {
			Assert.AreEqual("asks",OpenFromMenu(0,isAllProviders:false));
			Assert.AreEqual("asks",OpenFromMenu(long.MaxValue/2,isAllProviders:false));//a provider who is not in the database
			Assert.AreEqual("opened",OpenFromMenu(PrefC.GetLong(PrefName.PracticeDefaultProv),isAllProviders:false));
			Assert.AreEqual("opened",OpenFromMenu(0,isAllProviders:true));
		}
	}
}
