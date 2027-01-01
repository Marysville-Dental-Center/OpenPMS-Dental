// TYPED-TEXT (docs/port-notes/TYPED-TEXT.md): the program logs the user off by itself and closes the windows. Nobody may be there to read or answer, so nothing is shown or asked, and what a window could not
// save waits for its own user's next sign-in here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class LogOffL {
		private static volatile bool _isClosingWindows;
		///<summary>What could not be shown to its user. In memory only: it can be a patient's note. Locked.</summary>
		private static readonly List<(long userNum,string text)> _listWaiting=new List<(long userNum,string text)>();

		///<summary>The program closes the windows for a log-off of its own (the time ran out, or Windows was locked). False again before the log-on window comes, whose messages have to be seen.</summary>
		public static bool IsClosingWindows => _isClosingWindows;

		///<summary>Runs funcClose, which closes the windows. isForced: the program logs off by itself.</summary>
		public static bool CloseWindows(bool isForced,Func<bool> funcClose) {
			if(!isForced) {
				return funcClose();
			}
			_isClosingWindows=true;
			try {
				return funcClose();
			}
			finally {
				_isClosingWindows=false;
			}
		}

		///<summary>For the same user's next sign-in on this computer. Nobody's (0) is dropped, and so is a text that waits for them already: a window can be closed twice.</summary>
		public static void TellLater(long userNum,string text) {
			if(userNum==0 || text=="") {
				return;
			}
			lock(_listWaiting) {
				if(!_listWaiting.Contains((userNum,text))) {
					_listWaiting.Add((userNum,text));
				}
			}
		}

		///<summary>True when the program is closing the windows: text waits then. False: it is for the caller to show.</summary>
		public static bool IsToldLater(string text) {
			if(!_isClosingWindows) {
				return false;
			}
			TellLater(Security.CurUser?.UserNum??0,text);
			return true;
		}

		///<summary>How many texts wait, whoever's they are.</summary>
		public static int CountWaiting() {
			lock(_listWaiting) {
				return _listWaiting.Count;
			}
		}

		///<summary>What waits for this user, and nobody else's: it waits no more.</summary>
		public static List<string> TakeWaiting(long userNum) {
			lock(_listWaiting) {
				List<string> listTexts=_listWaiting.Where(x => x.userNum==userNum && userNum!=0).Select(x => x.text).ToList();
				_listWaiting.RemoveAll(x => x.userNum==userNum);
				return listTexts;
			}
		}

		///<summary>After the save of a window that closes was refused: whether it closes all the same. funcAsk asks the user. When the program closes the windows nobody is asked: it closes, and the user is told later.
		///A question that stands then is closed by the program, which is no answer: false, and nothing is told, as the program closes the window next, which saves once more or comes here again.
		///window: its title, for the text; "" when the window tells it itself.</summary>
		public static bool IsClosedUnsaved(string window,Func<bool> funcAsk) {
			long userNum=Security.CurUser?.UserNum??0;
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			string text=window=="" ? "" : window+": "+Lans.g("LogOffL","The last changes in this window may not be saved. Please look at it.");
			if(IsToldLater(text)) {
				return true;
			}
			if(funcAsk()) {
				return true;
			}
			if(!_isClosingWindows && generationSignIn!=ApiConnection.GetGenerationSignIn()) {//a log-off went over the question, and is done
				TellLater(userNum,text);
			}
			return false;
		}
	}
}
