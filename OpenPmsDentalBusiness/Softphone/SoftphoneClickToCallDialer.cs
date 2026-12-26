// Click to call (CRM-3c, docs/specs/click-to-call.md, section 7.1): the dialer over this workstation's softphone. Its state follows the
// service (on, installed, settings read) and the registration; a dial parses the target and hands the number as stored, its patient, its
// extension and its kind to SoftphoneService.Dial as a dial request (CRM-3b): the call is reported and the API's dial string dialled, or,
// unreported, the number with the dial prefix from its one home (the OpenPMS API's softphone record of this workstation, owner 2026-11-30;
// no copy is kept), as stored when there is none. One instance, held by the main window; no static state.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	public sealed class SoftphoneClickToCallDialer:IClickToCallDialer,IDisposable {
		///<summary>How long a dial waits for the API's dial prefix before dialling the number as stored (the softphone's own bound).</summary>
		public static readonly TimeSpan PrefixTimeout=SoftphoneService.PrefixTimeout;
		private readonly SoftphoneService _softphoneService;
		private readonly Action<string> _actionLog;
		private SoftphoneEngine? _engineHooked;
		private ClickToCallState _stateLast;

		public SoftphoneClickToCallDialer(SoftphoneService softphoneService,Action<string>? actionLog=null) {
			_softphoneService=softphoneService;
			_actionLog=actionLog??(x => { });
			_softphoneService.StatusChanged+=SoftphoneService_StatusChanged;
			HookEngine();
			_stateLast=ComputeState();
		}

		public event EventHandler? StateChanged;

		public ClickToCallState State => ComputeState();

		///<summary>Absent unless the softphone is on here; then Ready while registered, else NotRegistered.</summary>
		private ClickToCallState ComputeState() {
			if(!_softphoneService.IsEnabledOnThisWorkstation) {
				return ClickToCallState.Absent;
			}
			SoftphoneEngine? engine=_softphoneService.Engine;
			if(engine==null || !engine.IsRunning || _softphoneService.Registration.State!=SoftphoneRegistrationState.Registered) {
				return ClickToCallState.NotRegistered;
			}
			return ClickToCallState.Ready;
		}

		public bool Dial(CallTarget callTarget,string sourceWindow) {
			if(!CanDial(callTarget,sourceWindow)) {
				return false;
			}
			return DialRequest(callTarget,sourceWindow);
		}

		///<summary>Dial, awaited (the tests): false when nothing was placed.</summary>
		public Task<bool> DialAsync(CallTarget callTarget,string sourceWindow) {
			return Task.FromResult(Dial(callTarget,sourceWindow));
		}

		private bool CanDial(CallTarget callTarget,string sourceWindow) {
			if(ComputeState()!=ClickToCallState.Ready) {
				return false;
			}
			if(!callTarget.IsValid) {
				_actionLog("Click to call: the number of "+sourceWindow+" "+callTarget.Kind+" could not be dialled ("+callTarget.Number.Problem+").");
				return false;
			}
			return true;
		}

		///<summary>Hands the call to the softphone as a dial request (CRM-3b, crm.md 13.5): the number as stored, its patient, extension, text and
		///kind. The softphone reports it and dials the API's dial string, or, unreported, the number with the API's dial prefix (read then, at most
		///PrefixTimeout; the prefix's one home is the API, owner 2026-11-30). On the UI thread.</summary>
		private bool DialRequest(CallTarget callTarget,string sourceWindow) {
			SoftphoneDialRequest softphoneDialRequest=new SoftphoneDialRequest(callTarget.Number.Digits,callTarget.PatNum) {
				Extension=callTarget.Number.Extension,
				DisplayText=callTarget.Number.DisplayText,
				Kind=callTarget.Kind,
			};
			bool isPlaced=_softphoneService.Dial(softphoneDialRequest);
			if(!isPlaced) {
				_actionLog("Click to call: the number of "+sourceWindow+" "+callTarget.Kind+" could not be dialled.");
			}
			return isPlaced;
		}

		private void SoftphoneService_StatusChanged(object? sender,EventArgs e) {
			HookEngine();
			RaiseIfChanged();
		}

		private void Engine_RegistrationChanged(object? sender,SoftphoneRegistrationEventArgs e) {
			RaiseIfChanged();
		}

		///<summary>The engine is made at the first start, which may come after the dialer (Setup > Manage > Softphone).</summary>
		private void HookEngine() {
			SoftphoneEngine? engine=_softphoneService.Engine;
			if(engine==_engineHooked) {
				return;
			}
			if(_engineHooked!=null) {
				_engineHooked.RegistrationChanged-=Engine_RegistrationChanged;
			}
			_engineHooked=engine;
			if(engine!=null) {
				engine.RegistrationChanged+=Engine_RegistrationChanged;
			}
		}

		private void RaiseIfChanged() {
			ClickToCallState state=ComputeState();
			if(state==_stateLast) {
				return;
			}
			_stateLast=state;
			StateChanged?.Invoke(this,EventArgs.Empty);
		}

		public void Dispose() {
			_softphoneService.StatusChanged-=SoftphoneService_StatusChanged;
			if(_engineHooked!=null) {
				_engineHooked.RegistrationChanged-=Engine_RegistrationChanged;
				_engineHooked=null;
			}
		}
	}
}
