// READS-SETUP (docs/port-notes/READS-SETUP.md): Replication in the Setup menu. When the program reads through the OpenPMS API, replication and the report server are set up at the host, so the entry isn't
// offered and the window doesn't open. Else both are as they were. Nothing is shown; no database.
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
	public class ReplicationMenuTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Replication_IsOfferedOnlyWithoutTheApi(bool isRead) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				Func<ApiArea,bool>? funcWas=ApiRouting.FuncIsReadRoutedOverride;
				try {
					ApiRouting.FuncIsReadRoutedOverride=x => isRead;
					FormOpenDental formOpenDental=(FormOpenDental)RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));//only what makes the menu
					GC.SuppressFinalize(formOpenDental);
					typeof(FormOpenDental).GetMethod("LayoutSubMenuAdvSetup",FLAGS)!.Invoke(formOpenDental,new object[] { new MenuItemOD("Advanced Setup") });
					MenuItemOD menuItemOD=(MenuItemOD)typeof(FormOpenDental).GetField("_menuItemReplication",FLAGS)!.GetValue(formOpenDental)!;
					Assert.AreEqual(!isRead,menuItemOD.Available);
					Assert.AreEqual(!isRead,FormReplicationSetup.IsOffered());
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=funcWas;
				}
			});
		}
	}
}
