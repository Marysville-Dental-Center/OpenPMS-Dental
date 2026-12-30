// API-READS (docs/specs/api-reads.md, sections 4 and 15): how the tests of an open screen wait for it. The program works on an answer in threads of its own, so on a busy computer it is not drawn after so many
// seconds of the test's clock. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	///<summary>For the rigs whose screens have a clock of the test's and a queue in place of the window's thread.</summary>
	internal static class ScreenWaiting {
		///<summary>Nothing of the question was drawn yet, and no reason was told why not; or something that changed was asked for, and its answer is not taken yet. False while the screen waits for a time to
		///ask, or for nothing.</summary>
		public static bool IsUnderWay<TBody>(ScreenLoadState screenLoadState,bool isAsked,IApiSavedScreen? apiSavedScreen) where TBody:class {
			if(isAsked && screenLoadState==ScreenLoadState.Loading) {
				return true;
			}
			return apiSavedScreen is ApiScreenRefresh<TBody> apiScreenRefresh && apiScreenRefresh.Freshness.IsOutOfDate && apiScreenRefresh.Freshness.GetWait()==null;
		}

		///<summary>actionPass: a second of the test's clock, with whatever is asked and drawn in it.</summary>
		public static void PassUntil(Func<bool> func,Action actionPass,string what) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!func()) {
				if(stopwatch.Elapsed>TimeSpan.FromSeconds(20)) {
					Assert.Fail("Timed out waiting: "+what);
				}
				actionPass();
			}
		}
	}
}
