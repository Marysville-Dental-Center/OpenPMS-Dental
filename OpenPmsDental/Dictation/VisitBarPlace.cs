// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md, "The red bar"): where the red bar of a window goes, and
// where the window may be while it has one. The bar stands above the window, on the same screen, so it never lies over anything of that window. A window
// with no room above it (maximised, snapped, or dragged to the top) moves down by the bar's height, and gives up as much of its own height as would
// leave the screen at the bottom. Numbers only: no window is touched here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;

namespace OpenPmsDental {
	public static class VisitBarPlace {
		///<summary>At 96 DPI.</summary>
		public const int Height=32;
		///<summary>What Minimize, Maximize and Close take of a title bar at 96 DPI, with a margin.</summary>
		private const int _widthCaptionButtons=150;
		///<summary>A title bar at 96 DPI: Windows' own is 31, the program's 26 to 31.</summary>
		private const int _heightTitle=26;

		public static int Scale(int value96,float scale) {
			return (int)Math.Round(value96*scale,MidpointRounding.AwayFromZero);
		}

		///<summary>How much of a maximised window's edges is outside the screen, 0 for any other window. rectangle: as Windows has it, or proposes it.</summary>
		public static int GetOverhang(Rectangle rectangle,Rectangle area) {
			bool isMaximized=rectangle.Left<area.Left && rectangle.Right>area.Right;
			return isMaximized ? area.Left-rectangle.Left : 0;
		}

		///<summary>Where a window goes that Windows, the user or the program puts at rectangle: the same where the bar has room above it. canShrink: its layout
		///follows its size. border: how much of its bottom edge is not seen (the frame's drag border). isFit false: it cannot be moved without losing
		///something at the bottom, so it stays and its bar goes into its title bar (GetInTitle).</summary>
		public static Rectangle Fit(Rectangle rectangle,Rectangle area,int heightBar,int border,bool canShrink,out bool isFit) {
			isFit=true;
			int overhang=GetOverhang(rectangle,area);
			int top=area.Top+heightBar-overhang;
			if(rectangle.Top>=top) {
				return rectangle;
			}
			int bottomMost=Math.Max(area.Bottom+Math.Max(border,overhang),rectangle.Bottom);
			int bottom=Math.Min(bottomMost,top+rectangle.Height);
			if(bottom-top<rectangle.Height && !canShrink) {
				isFit=false;
				return rectangle;
			}
			return Rectangle.FromLTRB(rectangle.Left,top,rectangle.Right,bottom);
		}

		///<summary>The bar above a window. rectangleSeen: the window as it is seen, without its drag borders. widthNeeded: what the bar's own text and buttons
		///take; a narrower window has a bar wider than itself, kept on the screen. Empty: there is no room above it.</summary>
		public static Rectangle GetAbove(Rectangle rectangleSeen,Rectangle area,int heightBar,int widthNeeded) {
			int left=Math.Max(area.Left,rectangleSeen.Left);
			int right=Math.Min(area.Right,rectangleSeen.Right);
			int width=Math.Min(area.Width,Math.Max(right-left,widthNeeded));
			left=Math.Max(area.Left,Math.Min(left,area.Right-width));
			int top=rectangleSeen.Top-heightBar;
			return top<area.Top ? Rectangle.Empty : new Rectangle(left,top,width,heightBar);
		}

		///<summary>The bar over a window's title, for one that fills the screen and cannot give up height: Minimize, Maximize and Close stay free, and the title
		///is still in the taskbar. Empty: the title bar is too narrow for it.</summary>
		public static Rectangle GetInTitle(Rectangle rectangleSeen,Rectangle area,float scale,int widthNeeded) {
			int left=Math.Max(area.Left,rectangleSeen.Left);
			int right=Math.Min(area.Right,rectangleSeen.Right)-Scale(_widthCaptionButtons,scale);
			int top=Math.Max(area.Top,rectangleSeen.Top);
			return right-left<widthNeeded ? Rectangle.Empty : new Rectangle(left,top,right-left,(int)(_heightTitle*scale));//rounded down: at 125% the title bar is 32 px high, not 33
		}
	}
}
