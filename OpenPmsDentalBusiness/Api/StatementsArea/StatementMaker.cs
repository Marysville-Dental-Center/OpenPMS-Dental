// The statement, receipt, walkout or invoice that the Account module makes with one click (docs/port-notes/SP-STMT.md): stored, drawn and filed, and its PDF got. It is stored as sent from the start, so
// what was made is deleted again when a step fails or the user cancels: nobody got it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using DbStatement=OpenPmsDentalBusiness.Statement;

namespace OpenPmsDentalBusiness.Api.StatementsArea {
	public sealed class StatementMaker {
		private readonly DbStatement _statement;
		private readonly bool _isSinceBalZero;
		private readonly bool _isPdfNeeded;
		private bool _isCreateAnswered;
		private bool _isStored;
		private string _textNotDeleted="";
		///<summary>What is shown to be printed; null for an e-mail.</summary>
		public byte[]? Pdf { get; private set; }

		///<summary>isSinceBalZero: the API works out the first day.</summary>
		public StatementMaker(DbStatement statement,bool isSinceBalZero,bool isPdfNeeded) {
			_statement=statement;
			_isSinceBalZero=isSinceBalZero;
			_isPdfNeeded=isPdfNeeded;
		}

		///<summary>For a background thread. Throws ApiException, or OperationCanceledException once the token is cancelled, after it took back what it made.</summary>
		public void Make(CancellationToken cancellationToken) {
			try {
				_statement.StatementNum=ApiStatements.Create(_statement,_isSinceBalZero);
				_isCreateAnswered=true;
				_isStored=true;
				cancellationToken.ThrowIfCancellationRequested();
				ApiStatements.CopyFiled(ApiStatements.CreateDocument(_statement.StatementNum,false,false),_statement);
				cancellationToken.ThrowIfCancellationRequested();
				if(_isPdfNeeded) {
					Pdf=ApiStatements.GetPdf(_statement.StatementNum,false,false,false);
					cancellationToken.ThrowIfCancellationRequested();
				}
			}
			catch(Exception) {
				TakeBack();
				throw;
			}
		}

		///<summary>Deletes the statement and its document, if they are there. It never throws for the API's answer: GetLeftText says what is left.</summary>
		public void TakeBack() {
			if(!_isStored) {
				return;
			}
			try {
				Statements.DeleteStatements(new List<DbStatement> { _statement },forceImageDelete:true,from:ApiStatements.FromAccountModule);
				_isStored=false;
				_textNotDeleted="";
			}
			catch(Exception ex) when(ex is ApiException || ex is ApplicationException) {
				_textNotDeleted=ex.Message;
				ApiLog.Write("Account: StatementNum "+_statement.StatementNum+" was not finished and could not be deleted again ("+ex.GetType().Name+").");
			}
		}

		///<summary>What staff have to look after, to follow the message of apiException, which ended Make; "" when nothing is left.</summary>
		public string GetLeftText(ApiException? apiException=null) {
			if(_textNotDeleted!="") {
				return "\r\n\r\n"+Lans.g("StatementRun","It could not be deleted again, and stands in the account as sent. Delete it there.")
					+(_textNotDeleted==apiException?.Message ? "" : "\r\n"+_textNotDeleted);
			}
			if(!_isCreateAnswered && apiException is ApiUnavailableException apiUnavailableException && apiUnavailableException.MayHaveReachedApi) {
				return "\r\n\r\n"+Lans.g("StatementRun","It may be in the account all the same. Look there before you make it again.");
			}
			return "";
		}
	}
}
