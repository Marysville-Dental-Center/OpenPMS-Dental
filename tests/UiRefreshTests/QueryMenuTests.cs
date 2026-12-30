// API-READS (docs/specs/api-reads.md, section 9.1): queries and report files of the practice's own end when the reports are read through the OpenPMS API, which takes no SQL: the menus don't offer them then. Else
// they are as they were. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class QueryMenuTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void OwnQueries_AreNotOffered_OnceTheReportsAreReadThroughTheApi() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				Func<ApiArea,bool>? funcWas=ApiRouting.FuncIsReadRoutedOverride;
				try {
					ApiRouting.FuncIsReadRoutedOverride=x => false;
					Assert.IsTrue(FormUserQuery.AreQueriesOffered());
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
					Assert.IsFalse(FormUserQuery.AreQueriesOffered());
					FormOpenDental formOpenDental=(FormOpenDental)RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));//only its menu
					GC.SuppressFinalize(formOpenDental);
					MenuItemOD MakeMenu(string field) {
						MenuItemOD menuItemOD=new MenuItemOD("Sample");
						typeof(FormOpenDental).GetField(field,FLAGS)!.SetValue(formOpenDental,menuItemOD);
						return menuItemOD;
					}
					MenuItemOD menuItemUserQuery=MakeMenu("_menuItemUserQuery");
					MenuItemOD menuItemQueryFavorites=MakeMenu("_menuItemQueryFavorites");
					MenuItemOD menuItemCustomReports=MakeMenu("_menuItemCustomReports");
					menuItemCustomReports.Add(new MenuItemOD("Sample report"));
					typeof(FormOpenDental).GetMethod("SetMenuQueries",FLAGS)!.Invoke(formOpenDental,null);
					typeof(FormOpenDental).GetMethod("CheckCustomReports",FLAGS)!.Invoke(formOpenDental,null);
					Assert.IsFalse(menuItemUserQuery.Available || menuItemQueryFavorites.Available || menuItemCustomReports.Available);
					Assert.AreEqual(0,menuItemCustomReports.DropDown.Items.Count);
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=funcWas;
				}
			});
		}
	}
}
