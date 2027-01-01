// The schedule copy (docs/specs/schedule-copy.md, section 4): while nobody can sign in because the OpenPMS API or the domain does not answer, the log-on window offers the copy that this computer has for the user who
// is linked to the Windows account. Without such a copy, or for anybody else, it says nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormLogOn {
		private static readonly TimeSpan _timeSpanBetweenOffers=TimeSpan.FromSeconds(15);
		private readonly CancellationTokenSource _cancellationTokenSourceCopy=new CancellationTokenSource();
		private ScheduleCopy? _scheduleCopy;
		///<summary>What the last look found: written on its thread, read by the open copy.</summary>
		private volatile bool _isSignInPossible;

		///<summary>From Load, before the caches are cleared. It looks again and again while the window is open. Nothing is asked on the window's thread, for the server may be away: only where the sign-in still asks the
		///database is the domain's path read here, from the settings that are in memory.</summary>
		private async void OfferScheduleCopy() {
			if(_isSimpleSwitch || !ScheduleCopies.IsInThisBuild()) {
				return;
			}
			CancellationToken cancellationToken=_cancellationTokenSourceCopy.Token;
			FormClosed+=(sender,e) => _cancellationTokenSourceCopy.Cancel();
			try {
				string? ldapPathKnown=!(_signInSource is SignInFromDatabase) ? null : DomainLogin.IsEnabled() ? PrefC.GetString(PrefName.DomainLoginPath) : "";
				while(!cancellationToken.IsCancellationRequested) {
					ScheduleCopy? scheduleCopy=await Task.Run(() => {
						ScheduleCopy? scheduleCopyKept=ScheduleCopies.GetForLogOn();
						_isSignInPossible=scheduleCopyKept==null || (ScheduleCopies.IsApiReady() && IsDomainThere(ldapPathKnown));
						return _isSignInPossible ? null : scheduleCopyKept;
					},cancellationToken);
					if(cancellationToken.IsCancellationRequested || IsDisposed) {
						return;
					}
					ShowScheduleCopyOffer(scheduleCopy);
					await Task.Delay(_timeSpanBetweenOffers,cancellationToken);
				}
			}
			catch(OperationCanceledException) {//closed
				return;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Schedule copy: not offered in the log-on window: "+ex.GetType().Name);
			}
		}

		///<summary>ldapPathKnown null: the source of the sign-in says it, which can be the service. No answer from either is the same for whoever stands there: nobody can sign in.</summary>
		private bool IsDomainThere(string? ldapPathKnown) {
			try {
				string ldapPath=ldapPathKnown??"";
				if(ldapPathKnown==null) {
					DomainLoginSettings domainLoginSettings=_signInSource.GetDomainSettings();
					ldapPath=domainLoginSettings.IsUsable ? domainLoginSettings.LdapPath : "";
				}
				if(ldapPath=="") {
					return true;//people sign in without it
				}
				return DomainLogin.GetDirectory().GetDomainObjectGuid(ldapPath)!="";
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a directory throws many kinds
				ApiLog.Write("Schedule copy: the domain does not answer: "+ex.GetType().Name);
				return false;
			}
		}

		///<summary>Null for none.</summary>
		private void ShowScheduleCopyOffer(ScheduleCopy? scheduleCopy) {
			_scheduleCopy=scheduleCopy;
			labelScheduleCopy.Visible=scheduleCopy!=null;
			butScheduleCopy.Visible=scheduleCopy!=null;
			if(scheduleCopy!=null) {
				butScheduleCopy.Text=ScheduleCopyTexts.GetButton(scheduleCopy.CopiedAt,AppointmentPeriodReads.GetNow());
			}
		}

		private void butScheduleCopy_Click(object? sender,EventArgs e) {
			if(_scheduleCopy==null) {
				return;
			}
			using FormScheduleCopy formScheduleCopy=FormScheduleCopy.Make(_scheduleCopy,() => _isSignInPossible,isScheduleBehind:false);
			formScheduleCopy.ShowDialog(this);
		}
	}
}
