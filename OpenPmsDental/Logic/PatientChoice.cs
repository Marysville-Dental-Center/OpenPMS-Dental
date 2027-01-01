// READS-HELD (docs/port-notes/READS-S3.md, "While a patient is on the way"): a patient was chosen, and what shows them fails. The main window then has their number under the title of the one before, and what is entered
// next goes into a chart that nobody sees. So nobody is chosen then.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class PatientChoice {
		///<summary>Shows whoever was just chosen. When that fails before the title is theirs, nobody is chosen any more, and the failure goes on to whoever called: no answer, a refusal and a fault of the program alike. The
		///same patient again is left as they are. funcIsTitleOther: the title is of another patient than the number. actionNobody: takes the number, the title and the module to nobody.</summary>
		public static void Show(Action actionShow,Func<bool> funcIsTitleOther,Action actionNobody) {
			try {
				actionShow();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException) && funcIsTitleOther()) {
				actionNobody();
				if(ex is ApiException apiException) {
					throw MakeNotOpened(apiException);
				}
				throw;
			}
		}

		///<summary>For staff: what it means, and why.</summary>
		public static string GetTextNotOpened(ApiException apiException) {
			return Lans.g("PatientChoice","The patient could not be opened, so no patient is selected now.")+"\r\n"+apiException.Message;
		}

		///<summary>The same failure, with what it means first.</summary>
		private static ApiException MakeNotOpened(ApiException apiException) {
			string message=GetTextNotOpened(apiException);
			return apiException is ApiUnavailableException ? new ApiUnavailableException(apiException.OperationId,message,apiException)
				: new ApiException(apiException.OperationId,apiException.Status,apiException.Code,apiException.RequestId,message,apiException.RetryAfterSeconds,apiException);
		}
	}
}
