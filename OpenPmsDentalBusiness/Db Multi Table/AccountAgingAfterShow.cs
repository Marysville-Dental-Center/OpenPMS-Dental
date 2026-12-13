// PERF-FIX (docs/specs/performance-fixes.md, 2.2): the Account module's aging after the module shows, off the UI thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The figures the aging writes for one patient (the guarantor's family balances; zero for the other members).</summary>
	public sealed class AccountAgingFigures {
		public long PatNum;
		public double Bal_0_30;
		public double Bal_31_60;
		public double Bal_61_90;
		public double BalOver90;
		public double BalTotal;
		public double InsEst;
		public double PayPlanDue;

		public static AccountAgingFigures From(Patient patient) {
			return new AccountAgingFigures {
				PatNum=patient.PatNum,
				Bal_0_30=patient.Bal_0_30,
				Bal_31_60=patient.Bal_31_60,
				Bal_61_90=patient.Bal_61_90,
				BalOver90=patient.BalOver90,
				BalTotal=patient.BalTotal,
				InsEst=patient.InsEst,
				PayPlanDue=patient.PayPlanDue,
			};
		}

		///<summary>Copies the figures into patient, when it is the same patient.</summary>
		public void ApplyTo(Patient patient) {
			if(patient.PatNum!=PatNum) {
				return;
			}
			patient.Bal_0_30=Bal_0_30;
			patient.Bal_31_60=Bal_31_60;
			patient.Bal_61_90=Bal_61_90;
			patient.BalOver90=BalOver90;
			patient.BalTotal=BalTotal;
			patient.InsEst=InsEst;
			patient.PayPlanDue=PayPlanDue;
		}
	}

	///<summary>One Account module's deferred aging: Start runs the family's aging on a thread-pool thread (AccountModules.GetAll with
	///isAgingDeferred left it out) and reads the family's figures once; the module applies them when they come, if the result is still the latest
	///it asked for. Actions that read the guarantor's aging await GetPendingAsync first. No form code; one instance per module. Thread-safe.
	///</summary>
	public sealed class AccountAgingAfterShow {
		private readonly object _lock=new object();
		private readonly Func<long,List<AccountAgingFigures>?> _funcAge;
		private long _ticket;
		private System.Threading.Tasks.Task<List<AccountAgingFigures>?>? _taskPending;

		///<summary>funcAge is for the tests (default AgeFamily).</summary>
		public AccountAgingAfterShow(Func<long,List<AccountAgingFigures>?>? funcAge=null) {
			_funcAge=funcAge??AgeFamily;
		}

		///<summary>Starts the aging of guarantorNum's family off the caller's thread; returns this start's ticket. A newer Start or Clear supersedes it.
		///</summary>
		public long Start(long guarantorNum) {
			lock(_lock) {
				_ticket++;
				_taskPending=System.Threading.Tasks.Task.Run(() => _funcAge(guarantorNum));
				return _ticket;
			}
		}

		///<summary>No family shown: nothing pending, and any result still on its way is not the latest.</summary>
		public void Clear() {
			lock(_lock) {
				_ticket++;
				_taskPending=null;
			}
		}

		public bool IsLatest(long ticket) {
			lock(_lock) {
				return ticket==_ticket;
			}
		}

		public long GetTicket() {
			lock(_lock) {
				return _ticket;
			}
		}

		///<summary>The latest aging's result: the family's figures, or null when none was started or it was refused (the stored aging stands). A task
		///that has completed when nothing is pending; it faults only for a failure that is not the API's (the database), which the caller logs.
		///</summary>
		public System.Threading.Tasks.Task<List<AccountAgingFigures>?> GetPendingAsync() {
			lock(_lock) {
				return _taskPending??System.Threading.Tasks.Task.FromResult<List<AccountAgingFigures>?>(null);
			}
		}

		///<summary>The default: the family's aging as GetAccount ran it (Ledgers.ComputeAging; the API's updateAccountAging in the program), then the
		///family's figures read once. Null when the API refused or did not answer, logged as before: the family keeps its stored aging.</summary>
		public static List<AccountAgingFigures>? AgeFamily(long guarantorNum) {
			try {
				Ledgers.ComputeAging(guarantorNum,DateTime.Today);
			}
			catch(Api.ApiException ex) {
				//SP-STMT: the API's updateAccountAging could not be reached or refused; the account shows the aging stored last.
				Api.ApiLog.Write("Aging: the family of patient "+guarantorNum.ToString(CultureInfo.InvariantCulture)+" kept its stored aging ("+ex.GetType().Name+").");
				return null;
			}
			return Patients.GetFamily(guarantorNum).ListPats.Select(AccountAgingFigures.From).ToList();
		}
	}

	///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.3): the families' aging after a change to their accounts (Batch insurance payment, Edit
	///ERA, a broken appointment's charge), run through the caller's runner: the program's progress window, which runs it on a background thread.
	///</summary>
	public static class AgingUpdate {
		///<summary>Runs Ledgers.ComputeAging for the guarantors through actionRun. Returns the message of a refusal or failure the windows show ("The
		///account was saved, but its aging could not be updated now:"), or "" when it was done, or when the person stopped waiting (the aging goes
		///on, and the balances are right at the next refresh).</summary>
		public static string Run(List<long> listGuarantorNums,Action<Action> actionRun) {
			object lockResult=new object();
			string message="";
			actionRun(() => {
				try {
					Ledgers.ComputeAging(listGuarantorNums,DateTime.Today);
				}
				catch(Exception ex) when(ex is Api.ApiException || ex is ApplicationException) {
					lock(lockResult) {
						message=ex.Message;
					}
				}
			});
			lock(lockResult) {
				return message;
			}
		}
	}
}
