// READS-EDITPAT (docs/port-notes/READS-EDITPAT.md; docs/specs/api-reads.md, section 5.3): a WPF window whose content comes from the OpenPMS API, asked for in the background: what it shows while the answer is on
// its way, and when there is none. As Edit Patient does it with ScreenNoticePanel.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	///<summary>For one window, made in its Load, on its thread. The last question asked is the one that is shown. When the window closes, what is on its way is given up.</summary>
	public sealed class FrmLoad<T> {
		private const string TextNoAnswer="This could not be read. Please try again.";
		private readonly FrmODBase _frmODBase;
		private readonly System.Windows.Controls.Grid _grid;
		private readonly Border _border;
		private readonly TextBlock _textBlock;
		private readonly ScreenLoader<T> _screenLoader;
		private readonly ScreenLoadNotice _screenLoadNotice;
		private readonly string _textGone;
		///<summary>Nothing was shown yet: there is nothing that could stay.</summary>
		private bool _isEmpty;

		///<summary>textGone: for a record that is not there any more; "" for the common words.</summary>
		public FrmLoad(FrmODBase frmODBase,string textGone="") {
			_frmODBase=frmODBase;
			_textGone=textGone;
			_grid=(System.Windows.Controls.Grid)frmODBase.Content;
			_textBlock=new TextBlock {
				Margin=new Thickness(24),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Foreground=new SolidColorBrush(ColorOD.ToWpf(UiTheme.Text)),
			};
			_border=new Border { Child=_textBlock,Visibility=Visibility.Collapsed };
			_grid.Children.Add(_border);
			_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => frmODBase.Dispatcher.BeginInvoke(x),ShowNotice,Lang.g("ScreenLoad","Loading..."));
			_screenLoader=new ScreenLoader<T>(new DispatcherSynchronizationContext(frmODBase.Dispatcher),
				x => _screenLoadNotice.Tell(x==ScreenLoadState.Failed ? ScreenLoadState.Shown : x));//a failure is said in a message, and the window closes or stays as it was
			frmODBase.FormClosed+=(sender,e) => {
				_screenLoader.Dispose();
				_screenLoadNotice.Dispose();
			};
		}

		///<summary>What the window opens with: until it is there the window is empty and takes neither click nor key, and when that takes longer it says so. Without an answer it says why and closes, as with
		///Cancel.</summary>
		public void Open(Func<CancellationToken,Task<T>> funcRead,Action<T> actionShow) {
			_isEmpty=true;
			_grid.IsEnabled=false;
			_screenLoader.Start(funcRead,x => {
				_isEmpty=false;
				_grid.IsEnabled=true;
				actionShow(x);
				_frmODBase.SetFocusToFirst();
			},x => {
				Tell(x);
				_frmODBase.Close();
			});
		}

		///<summary>The same again after a change: what is shown stays until the answer is there, without taking a click, and stays also when there is none.</summary>
		public void Again(Func<CancellationToken,Task<T>> funcRead,Action<T> actionShow) {
			_screenLoader.Start(funcRead,actionShow,Tell);
		}

		private void Tell(Exception exception) {
			SetupListsL.Tell(Lang.g("ScreenLoad",_textGone!="" && exception is ApiException apiException && apiException.Status==404 ? _textGone : TextNoAnswer));
		}

		private void ShowNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			bool isCovering=screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || (_isEmpty && screenLoadNoticeKind!=ScreenLoadNoticeKind.None);
			_border.Background=isCovering ? new SolidColorBrush(ColorOD.ToWpf(UiTheme.Surface)) : Brushes.Transparent;//transparent, it takes the clicks all the same
			_textBlock.Text=text;
			_border.Visibility=screenLoadNoticeKind==ScreenLoadNoticeKind.None ? Visibility.Collapsed : Visibility.Visible;
			_grid.IsEnabled=!isCovering;
		}
	}
}
