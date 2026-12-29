// Online Payments and CC Recurring Charges are for users who may enter payments (owner, 2026-12-29). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPAYTests {
	[TestClass]
	public class PaymentListsPermissionTests {
		[TestInitialize]
		public void Init() {
			BPayDb.Begin();
		}

		[TestMethod]
		public void TheMenu_AsksForPaymentCreate() {
			BPayDb.LogInWith(EnumPermType.AccountModule,EnumPermType.Setup);
			foreach(string click in new[] { "menuItemOnlinePayments_Click","menuItemCCRecurring_Click" }) {
				object formOpenDental=RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					typeof(FormOpenDental).GetMethod(click,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formOpenDental,new object?[] { null,EventArgs.Empty });
					Assert.IsFalse(Application.OpenForms.Cast<Form>().Any(x => x is FormOnlinePayments || x is FormCreditRecurringCharges),click);
				});
				StringAssert.Contains(string.Join("\n",listMessages),GroupPermissions.GetDesc(EnumPermType.PaymentCreate),click);
			}
		}

		[TestMethod]
		public void WhoMayEnterPayments_IsNotRefused() {
			BPayDb.LogInWith(EnumPermType.PaymentCreate);
			List<string> listMessages=LedgerWindowRig.Run(() =>
				Assert.IsTrue((bool)typeof(FormOpenDental).GetMethod("IsAuthorizedForPaymentLists",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,null)!));
			Assert.AreEqual(0,listMessages.Count);
		}
	}
}
