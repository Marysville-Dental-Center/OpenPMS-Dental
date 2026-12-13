// The gallery of PAYPLAN-PROJ (docs/specs/payplan-projection.md; docs/port-notes/PAYPLAN-PROJ.md), as FitGallery draws the dynamic payment plan
// window in its state "ppproj-unavailable" (OpenPmsDental.FormPayPlanDynamic#ppproj-unavailable): the note shown in place of the charges to come
// when the OpenPMS API is not answering. FitGallery runs no Load, has no database and no API, so the note is set through the window's own method (by
// name), with a fictional address only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the dynamic payment plan window (FitGallery, after its sample content).</summary>
	public static class PayPlanProjGallery {
		public const string WINDOW="OpenPmsDental.FormPayPlanDynamic";
		public const string STATE_PREFIX="ppproj";
		public const string STATE_UNAVAILABLE="ppproj-unavailable";

		public static void Prepare(Control root,string window,string state) {
			if(window!=WINDOW || state!=STATE_UNAVAILABLE) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			string note=PayPlanProjections.FromException(new ApiUnavailableException("listProjectedPayPlanCharges","The OpenPMS API is not answering."),
				"api.example.com").Note;
			MethodInfo methodInfo=form.GetType().GetMethod("ShowScheduleNote",BindingFlags.Instance|BindingFlags.NonPublic)
				?? throw new MissingMethodException(form.GetType().Name,"ShowScheduleNote");
			methodInfo.Invoke(form,new object[] { note });
		}
	}
}
