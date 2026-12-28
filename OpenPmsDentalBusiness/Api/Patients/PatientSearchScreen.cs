// READS-S1 (docs/specs/api-reads.md, sections 5.3 and 15.4; docs/port-notes/READS-S1.md): the list of Select Patient without its window: what is asked for, given up when the next letter makes it useless,
// and shown. Get All shows the first patients at once and the others when all of them are there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>What a search found.</summary>
	public sealed class PatientSearchFound {
		public PtTableSearchParams Params { get; }
		public DataTable Table { get; }
		///<summary>Of a page: there is a next one.</summary>
		public bool HasMore { get; }
		///<summary>Of Get All: the others are on their way.</summary>
		public bool IsRestComing { get; }
		///<summary>Of Get All: why the others did not come.</summary>
		public Exception? ExceptionRest { get; }
		///<summary>It takes the place of the first part of the same patients, which stand in it as they were.</summary>
		public bool IsRest { get; }

		internal PatientSearchFound(PtTableSearchParams ptTableSearchParams,DataTable table,bool hasMore,bool isRestComing,bool isRest=false,Exception? exceptionRest=null) {
			Params=ptTableSearchParams;
			Table=table;
			HasMore=hasMore;
			IsRestComing=isRestComing;
			IsRest=isRest;
			ExceptionRest=exceptionRest;
		}
	}

	///<summary>For one window. All methods are called on its thread, and it is called there.</summary>
	public sealed class PatientSearchScreen:IDisposable {
		private readonly ScreenLoader<PatientSearchFound> _screenLoader;
		private readonly Action<PatientSearchFound> _actionShow;
		private readonly Action<ScreenLoadState,Exception?> _actionStateChanged;
		private readonly Func<PatientSearch,CancellationToken,Task<PatientSearchResult>> _funcRead;
		private Exception? _exception;
		///<summary>The last question, asked or answered.</summary>
		private string _question="";
		private PatientSearchRows _patientSearchRows=new PatientSearchRows();
		private PatientSearch? _patientSearch;
		///<summary>Of Get All, until its first patients are shown and the others are asked for.</summary>
		private PatientSearchFound? _patientSearchFoundFirst;

		///<param name="actionStateChanged">With the reason for Failed. Shown comes after actionShow.</param>
		///<param name="funcRead">Tests only.</param>
		public PatientSearchScreen(SynchronizationContext synchronizationContext,Action<PatientSearchFound> actionShow,Action<ScreenLoadState,Exception?> actionStateChanged,
			Func<PatientSearch,CancellationToken,Task<PatientSearchResult>>? funcRead=null)
		{
			_actionShow=actionShow;
			_actionStateChanged=actionStateChanged;
			_funcRead=funcRead??PatientSearches.ReadAsync;
			_screenLoader=new ScreenLoader<PatientSearchFound>(synchronizationContext,StateChanged,isOneAtATime:true);
		}

		public ScreenLoadState State => _screenLoader.State;

		///<summary>False, and nothing is asked: the same question is on its way, or, without isAnew, its answer is shown.</summary>
		public bool Ask(PtTableSearchParams ptTableSearchParams,bool isAnew) {
			PatientSearch? patientSearch=PatientSearches.MakeRequest(ptTableSearchParams);
			if(patientSearch!=null) {
				patientSearch.Offset=ptTableSearchParams.DoLimit ? (ptTableSearchParams.PageNum-1)*PatientSearches.ROWS_PAGE : 0;
				patientSearch.Limit=ptTableSearchParams.DoLimit ? PatientSearches.ROWS_PAGE : PatientSearches.ROWS_MANY;
			}
			string question=ptTableSearchParams.DoLimit+" "+JsonSerializer.Serialize(patientSearch,ApiJson.Options);
			if(question==_question && (State==ScreenLoadState.Loading || (State==ScreenLoadState.Shown && (!isAnew || _screenLoader.IsLoading)))) {
				return false;
			}
			_question=question;
			PatientSearchRows patientSearchRows=new PatientSearchRows();
			_patientSearchRows=patientSearchRows;
			_patientSearch=patientSearch;
			_screenLoader.Start(async cancellationToken => {
				if(patientSearch!=null) {
					patientSearchRows.Add(await _funcRead(patientSearch,cancellationToken).ConfigureAwait(false),patientSearch);
				}
				return new PatientSearchFound(ptTableSearchParams,PatientSearches.MakeTable(patientSearchRows.Rows,patientSearchRows.HasMore),patientSearchRows.HasMore,
					isRestComing:!ptTableSearchParams.DoLimit && patientSearchRows.HasMore);
			},Show,Fail);
			return true;
		}

		private void Show(PatientSearchFound patientSearchFound) {
			_patientSearchFoundFirst=patientSearchFound.IsRestComing ? patientSearchFound : null;
			_actionShow(patientSearchFound);
		}

		private void Fail(Exception exception) {
			_exception=exception;
		}

		private void StateChanged(ScreenLoadState screenLoadState) {
			_actionStateChanged(screenLoadState,screenLoadState==ScreenLoadState.Failed ? _exception : null);
			if(screenLoadState==ScreenLoadState.Shown && _patientSearchFoundFirst is PatientSearchFound patientSearchFound) {
				_patientSearchFoundFirst=null;
				AskForRest(patientSearchFound,_patientSearchRows,_patientSearch!);
			}
		}

		///<summary>What is shown stays, and can be chosen from, until all of them are there.</summary>
		private void AskForRest(PatientSearchFound patientSearchFoundFirst,PatientSearchRows patientSearchRows,PatientSearch patientSearch) {
			_screenLoader.Reload(async cancellationToken => {
				while(patientSearchRows.HasMore) {
					cancellationToken.ThrowIfCancellationRequested();
					patientSearchRows.Add(await _funcRead(patientSearch,cancellationToken).ConfigureAwait(false),patientSearch);
				}
				return new PatientSearchFound(patientSearchFoundFirst.Params,PatientSearches.MakeTable(patientSearchRows.Rows,false),hasMore:false,isRestComing:false,isRest:true);
			},_actionShow,ex => {
				_question="";//asked again, it is a new question
				_actionShow(new PatientSearchFound(patientSearchFoundFirst.Params,patientSearchFoundFirst.Table,hasMore:false,isRestComing:false,isRest:true,exceptionRest:ex));
			});
		}

		///<summary>The window closes: what is on its way is given up.</summary>
		public void Dispose() {
			_screenLoader.Dispose();
		}
	}
}
