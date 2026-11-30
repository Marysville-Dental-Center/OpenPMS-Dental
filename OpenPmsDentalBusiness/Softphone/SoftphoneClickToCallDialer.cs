// Click to call (CRM-3c, docs/specs/click-to-call.md, section 7.1): the dialer over this workstation's softphone. Its state follows the
// service (on, installed, settings read) and the registration; a dial parses the target, reads the dial prefix from its one home (the
// OpenPMS API's softphone record of this workstation, owner 2026-11-30; no copy is kept), puts it in front and hands the call, its patient
// and its extension to SoftphoneService.Dial. When the API is not used, has no record or does not answer in time, the number is dialled as
// stored. One instance, held by the main window; no static state.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Softphone {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	public sealed class SoftphoneClickToCallDialer:IClickToCallDialer,IDisposable {
		///<summary>How long a dial waits for the API's dial prefix before dialling the number as stored.</summary>
		public static readonly TimeSpan PrefixTimeout=TimeSpan.FromSeconds(3);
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
			_=DialWithPrefixAsync(callTarget,sourceWindow);
			return true;
		}

		///<summary>Dial, awaited (the tests): false when nothing was placed.</summary>
		public async Task<bool> DialAsync(CallTarget callTarget,string sourceWindow) {
			if(!CanDial(callTarget,sourceWindow)) {
				return false;
			}
			return await DialWithPrefixAsync(callTarget,sourceWindow);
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

		///<summary>Reads the prefix (at most PrefixTimeout), then dials. Deliberately without ConfigureAwait(false): the dial continues on the
		///caller's thread, the UI thread, where SoftphoneService.Dial runs.</summary>
		private async Task<bool> DialWithPrefixAsync(CallTarget callTarget,string sourceWindow) {
			string prefix=await ReadPrefixAsync();
			string digits=CallNumber.ApplyPrefix(callTarget.Number.Digits,prefix,callTarget.Kind);
			bool isPlaced=_softphoneService.Dial(digits,callTarget.PatNum,callTarget.Number.Extension,callTarget.Number.DisplayText);
			if(!isPlaced) {
				_actionLog("Click to call: the number of "+sourceWindow+" "+callTarget.Kind+" could not be dialled.");
			}
			return isPlaced;
		}

		///<summary>The API's dial prefix for this workstation, or "" (dialled as stored) when there is none, it is not valid, or the API does not
		///answer in time. Never throws.</summary>
		private async Task<string> ReadPrefixAsync() {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			try {
				Task<SoftphoneDialPrefix> taskRead=_softphoneService.DialPrefixStore.ReadAsync(cancellationTokenSource.Token);
				Task taskFirst=await Task.WhenAny(taskRead,Task.Delay(PrefixTimeout,cancellationTokenSource.Token));
				if(taskFirst!=taskRead) {
					cancellationTokenSource.Cancel();
					_actionLog("Click to call: the OpenPMS API did not give the dial prefix in time; the number is dialled as stored.");
					return "";
				}
				cancellationTokenSource.Cancel();//ends the delay
				SoftphoneDialPrefix softphoneDialPrefix=await taskRead;
				string prefix=softphoneDialPrefix.PrefixToDial;
				if(!CallNumber.IsValidPrefix(prefix)) {
					_actionLog("Click to call: the OpenPMS API's dial prefix is not 0 to 8 characters of digits, * and #; the number is dialled as stored.");
					return "";
				}
				return prefix;
			}
			catch(Exception ex) when(ex is OperationCanceledException || ex is InvalidOperationException) {
				//The store answers Unreachable rather than throw (ISoftphoneDialPrefixStore.ReadAsync); a dial never fails for want of a prefix.
				_actionLog("Click to call: the dial prefix could not be read ("+ex.GetType().Name+"); the number is dialled as stored.");
				return "";
			}
		}

		private void SoftphoneService_StatusChanged(object? sender,EventArgs e) {
			HookEngine();
			RaiseIfChanged();
		}

		private void Engine_RegistrationChanged(object? sender,SoftphoneRegistrationEventArgs e) {
			RaiseIfChanged();
		}

		///<summary>The engine is made at the first start, which may come after the dialer (Setup > Softphone).</summary>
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
