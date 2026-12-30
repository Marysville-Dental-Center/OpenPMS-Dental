// What the Statement window saves (docs/port-notes/LOST-CHANGES.md): what was changed in it, and nothing else, so that a statement that was sent while it was open stays sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormStatementOptions {
		///<summary>The statement as this window read it, with what its own steps have stored since. Null for a new one, which nobody else has: it is saved whole.</summary>
		private OpenPmsDentalBusiness.Statement? _statementLoaded;
		///<summary>For many statements: what the window showed for all of them as it opened. What was left so is not saved.</summary>
		private StatementsChange? _statementsChangeOpened;
		private List<string> _listNullFieldsOpened=new List<string>();

		private void Saves_KeepLoaded() {
			_statementLoaded=StatementCur.IsNew ? null : SetupListsL.Copy(StatementCur);//its own Copy would read the statement's lists
		}

		private void Saves_KeepOpened() {
			if(ListStatements!=null && IsReadThroughApi) {
				_statementsChangeOpened=GetChanges(out _listNullFieldsOpened);
			}
		}

		///<summary>False when somebody else changed the same since, and the user leaves it so. Throws ApiException.</summary>
		private bool Saves_TryUpdate(bool isSinceBalZero=false) {
			if(_statementLoaded!=null && ApiRouting.IsRouted(ApiArea.Statements)) {
				return ChangedElsewhereL.TrySave(this,() => ApiStatements.Update(StatementCur,_statementLoaded,isSinceBalZero));
			}
			if(isSinceBalZero) {
				ApiStatements.Update(StatementCur,isSinceBalZero:true);
			}
			else {
				Statements.Update(StatementCur);
			}
			return true;
		}

		///<summary>After the e-mail was sent. Without the answer the statement may still stand as not sent, and would be billed once more, so it is said what to do. False when it was not saved.</summary>
		private bool Saves_TryUpdateEmailed() {
			try {
				return Saves_TryUpdate();
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message+"\r\n\r\n"+Lan.g(this,"The e-mail was sent. Press Save to mark the statement as sent."));
				return false;
			}
		}

		///<summary>The window's own step gave the statement a document, and with it this date.</summary>
		private void Saves_TakeFiled(OpenPmsDentalBusiness.Statement statementFiled) {
			if(_statementLoaded!=null) {
				_statementLoaded.DateSent=statementFiled.DateSent;
			}
		}

		///<summary>Of what is chosen for many statements, only what was changed in the window. False when nothing was.</summary>
		private bool Saves_LeaveOutUnchanged(StatementsChange statementsChange,List<string> listNullFields) {
			bool isChanged=false;
			foreach(PropertyInfo propertyInfo in typeof(StatementsChange).GetProperties()) {
				if(!propertyInfo.CanWrite || propertyInfo.PropertyType.IsValueType && System.Nullable.GetUnderlyingType(propertyInfo.PropertyType)==null) {
					continue;
				}
				object? value=propertyInfo.GetValue(statementsChange);
				if(value!=null && _statementsChangeOpened!=null && Equals(value,propertyInfo.GetValue(_statementsChangeOpened))) {
					propertyInfo.SetValue(statementsChange,null);
					continue;
				}
				isChanged|=value!=null;
			}
			listNullFields.RemoveAll(x => _statementsChangeOpened!=null && _listNullFieldsOpened.Contains(x));
			return isChanged || listNullFields.Count>0;
		}
	}
}
