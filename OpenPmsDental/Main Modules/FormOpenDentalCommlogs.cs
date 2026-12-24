// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 7, "The API away"): at each sign-in, the commlog entries this computer kept for the user because the program closed
// without being able to save them: sent again on a thread of its own, and what is left offered.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private void BeginCommlogsKeptThread() {
			if(Security.CurUser==null) {
				return;
			}
			CommlogsKept commlogsKept=CommlogsKept.ForCurrentUser();
			if(commlogsKept.GetAll().Count==0) {
				return;
			}
			long userNum=Security.CurUser.UserNum;
			ODThread odThread=new ODThread(o => {
				List<CommlogKept> listKept=commlogsKept.SendAgain();
				if(listKept.Count==0) {
					return;
				}
				BeginInvoke(() => {
					if(Security.CurUser?.UserNum==userNum) {
						CommlogL.Offer(commlogsKept,listKept);
					}
				});
			});
			odThread.AddExceptionHandler(ex => Logger.WriteError("The commlogs kept on this computer were not offered: "+ex.GetType().Name,"Commlog"));
			odThread.Name="CommlogsKept";
			odThread.Start(true);
		}
	}
}
