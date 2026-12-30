// CLICKS (docs/port-notes/CLICKS.md): a window that saves something as it opens. The save goes first, off the window's thread, and names the window's list, so that its answer brings the list: one call where
// there were two, one behind the other. Whatever the save did not bring is asked for as ever.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Made on the window's thread and given to the window's question (IApiScreenAsked.FirstSave); ApiScreen runs it before it asks. Once, however often and for whatever filter is asked.</summary>
	public sealed class ApiFirstSave {
		private readonly object _lock=new object();
		private readonly Action _actionSave;
		///<summary>The screens behind the window: they hear of the save too, also when the window is closed meanwhile.</summary>
		private readonly IReadOnlyList<IApiSavedScreen> _listScreensBehind;
		private bool _isRun;

		///<param name="actionSave">One save. It runs off the window's thread, keeps to itself what goes wrong, for the window to say, and throws nothing: the list is asked for all the same.</param>
		public ApiFirstSave(Action actionSave) {
			_actionSave=actionSave;
			_listScreensBehind=ApiSaveScope.GetScreens();
		}

		///<summary>Null: the save brought nothing, or it was sent before. While it is on its way, whoever asks for something else waits, so that no list is without it.</summary>
		internal ApiNamedScreenAnswer? Run(ApiNamedScreen? apiNamedScreen) {
			lock(_lock) {
				if(_isRun) {
					return null;
				}
				_isRun=true;
				ScreenToBring screenToBring=new ScreenToBring(apiNamedScreen);
				ApiSaveScope.RunFor(_listScreensBehind.Prepend(screenToBring).ToList(),_actionSave);
				return screenToBring.Answer;
			}
		}

		///<summary>The window's list, which is not open yet, as the save sees it.</summary>
		private sealed class ScreenToBring:IApiSavedScreen {
			private readonly ApiNamedScreen? _apiNamedScreen;
			private readonly ApiFreshness _apiFreshness=new ApiFreshness(TimeProvider.System);

			public ScreenToBring(ApiNamedScreen? apiNamedScreen) {
				_apiNamedScreen=apiNamedScreen;
			}

			public ApiNamedScreenAnswer? Answer { get; private set; }

			public ApiNamedScreen? GetNamed(ApiOperation apiOperationSave) {
				return _apiNamedScreen;
			}

			public ApiFreshnessCall BeginSave(bool isScreenNamed) {
				return _apiFreshness.BeginSave(isScreenNamed);
			}

			public void SaveDone(ApiFreshnessCall call,ApiAsOf? asOf) {
			}

			public void SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer) {
				Answer=apiNamedScreenAnswer;
			}

			public void SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown) {
			}
		}
	}
}
