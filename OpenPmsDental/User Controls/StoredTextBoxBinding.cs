// NAMES-2 (docs/specs/record-names-2.md, section 5.5; the owner's choice A, "Names, saved as numbers"): a box where staff type a stored text
// (Edit Task's description, a task note) shows each record the text names by its name, kept as one unit: typing before and after it is free,
// Backspace or Delete next to it removes the whole name, and the text is saved with the record's reference ("claim #456") in the name's place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public sealed class StoredTextBoxBinding {
		private readonly RichTextBox _richTextBox;
		private List<(string shown,string words)> _listSpans=new List<(string,string)>();

		public StoredTextBoxBinding(RichTextBox richTextBox) {
			_richTextBox=richTextBox;
			_richTextBox.KeyDown+=RichTextBox_KeyDown;
		}

		///<summary>Whether the box shows a name (a text with no reference is shown and saved as it is).</summary>
		public bool HasNames => _listSpans.Count>0;

		///<summary>Shows the stored text with its records named in full, each name protected as one unit.</summary>
		public void SetStored(string? textStored,StoredTextNamer storedTextNamer) {
			string text=textStored??"";
			List<StoredReference> listReferences=StoredTextNames.Find(text);
			if(listReferences.Count==0) {
				_listSpans=new List<(string,string)>();
				_richTextBox.Text=text;
				return;
			}
			RecordNameBook recordNameBook=storedTextNamer.GetBook(StoredTextNames.GetRecords(listReferences));
			(string textShown,List<(int start,int length,string shown,string words)> listSpans)
				=StoredTextNames.RenderForEdit(text,listReferences,recordNameBook,storedTextNamer.IsShowingPaymentNums);
			_listSpans=listSpans.Select(x => (x.shown,x.words)).ToList();
			_richTextBox.Text=textShown;
			foreach((int start,int length,string shown,string words) in listSpans) {
				//The box keeps a line break as one character.
				int start1=start-CountCrLf(textShown,start);
				_richTextBox.Select(start1,length);
				_richTextBox.SelectionProtected=true;
			}
			_richTextBox.Select(0,0);
		}

		///<summary>The text as it is saved: each name the box still shows back as its reference; what the user typed as typed.</summary>
		public string GetStored() {
			if(_listSpans.Count==0) {
				return _richTextBox.Text;
			}
			return StoredTextNames.ToStored(_richTextBox.Text,_listSpans);
		}

		///<summary>Backspace or Delete next to (or over) a name removes the whole name, which the box otherwise protects.</summary>
		private void RichTextBox_KeyDown(object? sender,KeyEventArgs e) {
			if(_listSpans.Count==0 || _richTextBox.ReadOnly || (e.KeyCode!=Keys.Back && e.KeyCode!=Keys.Delete)) {
				return;
			}
			int selectionStart=_richTextBox.SelectionStart;
			int selectionLength=_richTextBox.SelectionLength;
			int indexFrom=selectionLength>0 ? selectionStart : (e.KeyCode==Keys.Back ? selectionStart-1 : selectionStart);
			int indexTo=selectionLength>0 ? selectionStart+selectionLength : indexFrom+1;
			if(indexFrom<0 || indexTo>_richTextBox.TextLength) {
				return;
			}
			int start=indexFrom;
			int end=indexTo;
			bool isProtected=false;
			for(int i=indexFrom;i<indexTo;i++) {
				if(IsProtectedAt(i)) {
					isProtected=true;
					break;
				}
			}
			if(!isProtected) {
				_richTextBox.Select(selectionStart,selectionLength);
				return;
			}
			while(start>0 && IsProtectedAt(start-1)) {
				start--;
			}
			while(end<_richTextBox.TextLength && IsProtectedAt(end)) {
				end++;
			}
			_richTextBox.Select(start,end-start);
			_richTextBox.SelectionProtected=false;
			_richTextBox.SelectedText="";
			e.Handled=true;
			e.SuppressKeyPress=true;
		}

		private bool IsProtectedAt(int index) {
			_richTextBox.Select(index,1);
			return _richTextBox.SelectionProtected;
		}

		private static int CountCrLf(string text,int indexEnd) {
			int count=0;
			for(int i=0;i+1<Math.Min(indexEnd,text.Length);i++) {
				if(text[i]=='\r' && text[i+1]=='\n') {
					count++;
				}
			}
			return count;
		}
	}
}
