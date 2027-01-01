// The window of an alert category with the database: a type that the window does not list stays in its category. The window is never shown; a scratch database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class AlertCategoryTypesDbTests {
		private long _alertCategoryNum;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			_alertCategoryNum=AlertCategories.Insert(new AlertCategory { Description="Front desk",InternalName="" });
			AlertCategoryLinks.Insert(new AlertCategoryLink(_alertCategoryNum,AlertType.CallbackRequested));
			AlertCategoryLinks.Insert(new AlertCategoryLink(_alertCategoryNum,AlertType.Generic));
			Cache.Refresh(InvalidType.AlertCategories,InvalidType.AlertCategoryLinks);
		}

		[TestCleanup]
		public void TestCleanup() {
			DataCore.NonQ("DELETE FROM alertcategorylink WHERE AlertCategoryNum="+_alertCategoryNum);
			DataCore.NonQ("DELETE FROM alertcategory WHERE AlertCategoryNum="+_alertCategoryNum);
			Cache.Refresh(InvalidType.AlertCategories,InvalidType.AlertCategoryLinks);
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		[TestMethod]
		public void ATypeThatIsNotListed_StaysWhenTheCategoryIsSaved() {
			WindowRig.Run(() => {
				FrmAlertCategoryEdit frmAlertCategoryEdit=new FrmAlertCategoryEdit(AlertCategories.GetOne(_alertCategoryNum));
				WindowRig.Call(frmAlertCategoryEdit,"FrmAlertCategoryEdit_Load");
				List<AlertType> listAlertTypesShown=WindowRig.Get<List<AlertType>>(frmAlertCategoryEdit,"_listAlertTypesShown");
				WpfControls.UI.ListBox listBoxAlertTypes=WindowRig.Get<WpfControls.UI.ListBox>(frmAlertCategoryEdit,"listBoxAlertTypes");
				listBoxAlertTypes.SetSelected(listAlertTypesShown.IndexOf(AlertType.Generic),false);
				listBoxAlertTypes.SetSelected(listAlertTypesShown.IndexOf(AlertType.Pearl),true);
				WindowRig.Call(frmAlertCategoryEdit,"butSave_Click");
			});
			Assert.AreEqual("4,40",DataCore.GetScalar("SELECT GROUP_CONCAT(AlertType ORDER BY AlertType) FROM alertcategorylink WHERE AlertCategoryNum="+_alertCategoryNum));
		}

		[TestMethod]
		public void TheBuiltInCategoryEServices_IsShownByWhatItIsAbout() {
			Assert.AreEqual("Online Services",AlertCategories.GetDescriptionShown(new AlertCategory { IsHQCategory=true,InternalName="eServices",Description="eServices" }));
			Assert.AreEqual("Front desk",AlertCategories.GetDescriptionShown(AlertCategories.GetOne(_alertCategoryNum)));
		}
	}
}
