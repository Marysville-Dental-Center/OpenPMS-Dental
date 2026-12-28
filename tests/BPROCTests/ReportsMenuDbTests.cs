// Reports > Standard Favorites: the entries of Production and Income ask the same as in Reports > Standard. The two reports that Insurance Claims opens ask for the
// permission of their entries in the Reports menu. Windows are opened and closed by the test. Synthetic data only.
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

		///<summary>Presses a button of Insurance Claims: the name of the window that opened, or the text of the message box.</summary>
		private static string PressInInsuranceClaims(string handler,string tag) {
			string opened="";
			List<string> listTexts=WindowRig.Run(() => {
				using FormClaimsSend formClaimsSend=new FormClaimsSend();
				WindowRig.CallWith(formClaimsSend,handler,new ODToolBarButtonClickEventArgs(new ODToolBarButton("",-1,"",tag)));
				foreach(Form form in Application.OpenForms.Cast<Form>().ToList()) {
					opened+=form.GetType().Name;
					form.Close();
				}
			});
			return opened+string.Join(" | ",listTexts.Select(x => x.Trim().Split('.')[0]));//a message box has its text twice
		}

		[TestMethod]
		public void InsuranceClaims_ItsTwoReports_AskForTheirPermission() {
			long GetNum(string internalName) {
				return DisplayReports.GetByInternalName(internalName).DisplayReportNum;
			}
			string Press(params long[] arrayReportNums) {
				long userGroupNum=UserGroupT.CreateUserGroup("Reports "+Guid.NewGuid().ToString("N").Substring(0,8));
				foreach(long reportNum in arrayReportNums) {
					GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.Reports,FKey=reportNum });
				}
				GroupPermissions.RefreshCache();
				Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
				return PressInInsuranceClaims("ToolBarHistory_ButtonClick","OutstandingClaims")+"; "+PressInInsuranceClaims("ToolBarMain_ButtonClick","ProcsNotBilled");
			}
			const string NO="You do not have permission to run this report";
			long outstanding=GetNum(DisplayReports.ReportNames.OutstandingInsClaims);
			long notBilled=GetNum(DisplayReports.ReportNames.ProcNotBilledIns);
			Assert.AreEqual(NO+"; "+NO,Press());
			Assert.AreEqual(nameof(FormRpOutstandingIns)+"; "+NO,Press(outstanding));
			Assert.AreEqual(NO+"; "+nameof(FormRpProcNotBilledIns),Press(notBilled));
			Assert.AreEqual(nameof(FormRpOutstandingIns)+"; "+nameof(FormRpProcNotBilledIns),Press(0));//0: every report
		}
	}
}
