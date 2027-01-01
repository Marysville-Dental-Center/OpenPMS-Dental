// CRM-1: the CRM module's place in the main window (docs/specs/crm.md, 11.2): one ElementHost, docked to fill, around the WPF module CtrlCrm, as the
// Imaging module hosts its WPF parts. Laid out by code; it has no other control.
// PERF-FIX (docs/specs/performance-fixes.md, 3): the WPF module is built when the module is first shown, not with the main window. Until then this
// control keeps what the CRM's host and the main window set (the sign-in's CRM, the inbox count, the banner, what is loading, Refresh's action)
// and gives it to the module when it is built, so the module shows the same as if it had been there from the start.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental {
	public class ControlCrm:UserControl {
		private System.Windows.Forms.Integration.ElementHost? _elementHost;
		private CtrlCrm? _ctrlCrm;
		//What was set before the module was built.
		private CrmUi? _crmUi;
		private string _badgeText="";
		private string _textBanner="";
		private bool _isSyncProblem;
		private ScreenLoadState _screenLoadState=ScreenLoadState.Loading;
		private string _textFailed="";
		private Action? _actionRecheck;
		///<summary>The first list of the sign-in's CRM got no answer; set by its host.</summary>
		public Action? ActionFirstListFailed { get; set; }

		public ControlCrm() {
			BackColor=UiTheme.Surface;
		}

		///<summary>The WPF module once it is built (the module shown once); null before.</summary>
		public CtrlCrm? CtrlCrmIfBuilt {
			get {
				return _ctrlCrm;
			}
		}

		///<summary>Builds the WPF module now if it is not built yet, with what was set before, and returns it. On the UI thread.</summary>
		public CtrlCrm EnsureBuilt() {
			if(_ctrlCrm!=null) {
				return _ctrlCrm;
			}
			CtrlCrm ctrlCrm=new CtrlCrm();
			ctrlCrm.ActionRecheck=_actionRecheck;
			ctrlCrm.ActionFirstListFailed=() => ActionFirstListFailed?.Invoke();
			if(_crmUi!=null) {
				ctrlCrm.Initialize(_crmUi);
			}
			ctrlCrm.SetInboxCount(_badgeText);
			ctrlCrm.ShowBanner(_textBanner,_isSyncProblem);
			ctrlCrm.ShowLoadState(_screenLoadState,_textFailed);
			ctrlCrm.SetWriteEnabled();
			_ctrlCrm=ctrlCrm;
			_elementHost=new System.Windows.Forms.Integration.ElementHost();
			_elementHost.Dock=DockStyle.Fill;
			_elementHost.BackColor=UiTheme.Surface;
			_elementHost.Child=ctrlCrm;
			Controls.Add(_elementHost);
			return ctrlCrm;
		}

		protected override void OnVisibleChanged(EventArgs e) {
			if(Visible) {
				EnsureBuilt();
			}
			base.OnVisibleChanged(e);
		}

		///<summary>UI-ORG-1: asks again while the module shows why the CRM is not there; set by the main window.</summary>
		public Action? ActionRecheck {
			get {
				return _actionRecheck;
			}
			set {
				_actionRecheck=value;
				if(_ctrlCrm!=null) {
					_ctrlCrm.ActionRecheck=value;
				}
			}
		}

		///<summary>The sign-in's CRM (CtrlCrm.Initialize).</summary>
		public void Initialize(CrmUi crmUi) {
			_crmUi=crmUi;
			_ctrlCrm?.Initialize(crmUi);
		}

		///<summary>At log off (CtrlCrm.Clear).</summary>
		public void Clear() {
			_crmUi=null;
			_ctrlCrm?.Clear();
		}

		public void SetInboxCount(string badgeText) {
			_badgeText=badgeText;
			_ctrlCrm?.SetInboxCount(badgeText);
		}

		public void ShowBanner(string text,bool isSyncProblem=false) {
			_textBanner=text;
			_isSyncProblem=isSyncProblem;
			_ctrlCrm?.ShowBanner(text,isSyncProblem);
		}

		public void SetWriteEnabled() {
			_ctrlCrm?.SetWriteEnabled();
		}

		///<summary>What the check after the sign-in says (CrmEntry): loading, why it cannot be shown, or the CRM is there.</summary>
		public void ShowLoadState(ScreenLoadState screenLoadState,string textFailed="") {
			_screenLoadState=screenLoadState;
			_textFailed=textFailed;
			if(screenLoadState!=ScreenLoadState.Shown) {
				_textBanner="";//as CtrlCrm.ShowLoadState clears the banner
				_isSyncProblem=false;
			}
			_ctrlCrm?.ShowLoadState(screenLoadState,textFailed);
		}

		///<summary>Whether the Inbox tab is on screen; never before the module is built.</summary>
		public bool IsInboxShown {
			get {
				return _ctrlCrm!=null && _ctrlCrm.IsInboxShown;
			}
		}

		///<summary>Only once built: an inbox nobody has seen is read when it is first shown (RefreshShown).</summary>
		public void RefreshFromTimer() {
			_ctrlCrm?.RefreshFromTimer();
		}

		///<summary>Whether no list of this sign-in's CRM is there yet.</summary>
		public bool IsNothingRead {
			get {
				return _ctrlCrm==null || _ctrlCrm.IsNothingRead;
			}
		}

		public void ShowInboxTab() {
			EnsureBuilt().ShowInboxTab();
		}

		public void RefreshShown() {
			EnsureBuilt().RefreshShown();
		}
	}
}
