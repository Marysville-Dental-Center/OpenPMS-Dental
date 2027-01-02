// TYPED-IN-LISTS: what is typed on a closed or open combo box. Letters that follow each other within a second are one text: "lat" finds Latex, and doesn't jump to L, then A, then T.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;

namespace OpenPmsDental.UI {
	///<summary>One for each box.</summary>
	public sealed class TypedSearch {
		public static readonly TimeSpan PAUSE=TimeSpan.FromSeconds(1);
		private string _typed="";
		private long _timestampLast;

		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;

		///<summary>The letter, digit or space of a key, also of the number pad. Null for any other key.</summary>
		public static char? GetChar(Keys keyCode) {
			if(keyCode>=Keys.NumPad0 && keyCode<=Keys.NumPad9) {
				return (char)('0'+(keyCode-Keys.NumPad0));
			}
			if((keyCode>=Keys.A && keyCode<=Keys.Z) || (keyCode>=Keys.D0 && keyCode<=Keys.D9) || keyCode==Keys.Space) {
				return (char)keyCode;
			}
			return null;
		}

		///<summary>The item to go to, -1 to stay. indexSelected: -1 for none. funcGetText: the text that an item shows.</summary>
		public int Find(char charKey,int indexSelected,int count,Func<int,string> funcGetText) {
			long timestamp=TimeProvider.GetTimestamp();
			if(_typed!="" && TimeProvider.GetElapsedTime(_timestampLast,timestamp)>PAUSE) {
				_typed="";
			}
			if(charKey==' ' && _typed=="") {
				return -1;//no text begins with it
			}
			_timestampLast=timestamp;
			_typed+=charKey;
			bool isOneLetter=_typed.Trim(_typed[0])=="";//the same one again goes on to the next
			string text=isOneLetter ? _typed.Substring(0,1) : _typed;
			int indexStart=isOneLetter ? indexSelected+1 : Math.Max(indexSelected,0);//the item that the first letters found can be the one
			for(int i=0;i<count;i++) {
				int index=(indexStart+i)%count;
				if(funcGetText(index).StartsWith(text,StringComparison.CurrentCultureIgnoreCase)) {
					return index==indexSelected ? -1 : index;
				}
			}
			return -1;//together they are found nowhere: the last one isn't looked for alone
		}
	}
}
