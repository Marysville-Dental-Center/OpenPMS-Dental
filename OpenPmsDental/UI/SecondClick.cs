// READS-HELD (docs/port-notes/READS-S3.md, "While a patient is on the way"): a double click whose first click puts something over the list. Windows makes a double click of two clicks on one control; here the second one falls on
// what lies over it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenPmsDental.UI {
	///<summary>For one list. Both methods are called in a MouseDown.</summary>
	public sealed class SecondClick {
		private bool _isFirstNoted;
		private int _msFirst;
		private Point _pointFirst;

		///<summary>A press on the list.</summary>
		public void NoteFirst(Control control,MouseEventArgs e) {
			_isFirstNoted=e.Button==MouseButtons.Left;
			_msFirst=GetMessageTime();
			_pointFirst=control.PointToScreen(e.Location);
		}

		///<summary>Whether this press, on what lies over the list, makes a double click with the one before. True once.</summary>
		public bool IsSecond(Control control,MouseEventArgs e) {
			bool isSecond=_isFirstNoted && e.Button==MouseButtons.Left && IsDoubleClick(_msFirst,_pointFirst,GetMessageTime(),control.PointToScreen(e.Location));
			_isFirstNoted=false;
			return isSecond;
		}

		///<summary>By this computer's settings of the mouse. The times are those of the mouse, not of when the program came to it: it may have been busy with the first click.</summary>
		public static bool IsDoubleClick(int msFirst,Point pointFirst,int msSecond,Point pointSecond) {
			int ms=unchecked(msSecond-msFirst);//the clock starts again after 49 days
			Size size=SystemInformation.DoubleClickSize;
			return ms>=0 && ms<=SystemInformation.DoubleClickTime && Math.Abs(pointSecond.X-pointFirst.X)<=size.Width/2 && Math.Abs(pointSecond.Y-pointFirst.Y)<=size.Height/2;
		}

		[DllImport("user32.dll")]
		private static extern int GetMessageTime();
	}
}
