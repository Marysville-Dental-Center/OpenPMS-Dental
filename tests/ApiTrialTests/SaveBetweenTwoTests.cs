// The one save that stands between two steps of the other window (Trial/SaveBetweenTwo.cs), without a service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class SaveBetweenTwoTests {
		private readonly List<string> _listDone=new List<string>();

		private void Send(SaveBetweenTwo saveBetweenTwo,string who,string operationId,bool isSuccess=true) {
			saveBetweenTwo.Wait(operationId);
			lock(_listDone) {
				_listDone.Add(who+" "+operationId);
			}
			saveBetweenTwo.SetAnswered(operationId,isSuccess);
		}

		private static SaveBetweenTwo Make(string name,bool isFirst,double seconds) {
			return new SaveBetweenTwo(name,isFirst,isFirst ? "save" : "pay","read",2,TimeSpan.FromSeconds(seconds));
		}

		[TestMethod]
		public void TheSave_StandsBeforeTheSecondTimeItIsAsked_InEveryRound() {
			for(int i=0;i<20;i++) {
				_listDone.Clear();
				string name="ApiTrial-"+Guid.NewGuid().ToString("N");
				using SaveBetweenTwo first=Make(name,true,20);
				using SaveBetweenTwo second=Make(name,false,20);
				Task task=Task.Run(() => {
					Send(first,"first","read");
					Send(first,"first","save");
				});
				Send(second,"second","read");
				Send(second,"second","read");
				Send(second,"second","pay");
				Send(second,"second","read");//afterwards nobody waits
				task.GetAwaiter().GetResult();
				Assert.AreEqual("",first.NotMet+second.NotMet);
				int save=_listDone.IndexOf("first save");
				Assert.IsTrue(_listDone.IndexOf("second read")<save && save<_listDone.LastIndexOf("second read",_listDone.IndexOf("second pay")),string.Join(", ",_listDone));
			}
		}

		[TestMethod]
		public void WhenTheTwoDoNotMeet_ItIsSaid() {
			string name="ApiTrial-"+Guid.NewGuid().ToString("N");
			using(SaveBetweenTwo alone=Make(name+"a",true,0.1)) {
				StringAssert.Contains(alone.NotMet,"was not sent");
				Send(alone,"first","save");
				StringAssert.Contains(alone.NotMet,"did not ask in time");
			}
			using(SaveBetweenTwo alone=Make(name+"b",false,0.1)) {
				Send(alone,"second","read");
				StringAssert.Contains(alone.NotMet,"was not asked 2 times");
				Send(alone,"second","read");
				StringAssert.Contains(alone.NotMet,"came nothing");
				Send(alone,"second","pay");
				StringAssert.Contains(alone.NotMet,"did not save in time");
			}
			using SaveBetweenTwo first=Make(name+"c",true,20);
			using SaveBetweenTwo second=Make(name+"c",false,20);
			Task task=Task.Run(() => Send(first,"first","save"));
			Send(second,"second","read");
			Send(second,"second","read");
			Send(second,"second","read");
			task.GetAwaiter().GetResult();
			StringAssert.Contains(second.NotMet,"at another place");
		}

		[TestMethod]
		public void ASaveThatWasRefused_IsNone() {
			string name="ApiTrial-"+Guid.NewGuid().ToString("N");
			using SaveBetweenTwo first=Make(name,true,20);
			using SaveBetweenTwo second=Make(name,false,0.5);
			Task task=Task.Run(() => Send(first,"first","save",isSuccess:false));
			Send(second,"second","read");
			Send(second,"second","read");
			Send(second,"second","pay");
			task.GetAwaiter().GetResult();
			StringAssert.Contains(first.NotMet,"was not taken");
			StringAssert.Contains(second.NotMet,"did not save in time");
		}
	}
}
