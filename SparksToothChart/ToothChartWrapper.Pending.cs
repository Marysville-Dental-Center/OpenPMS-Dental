// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2b.md): what was dictated and is not added to the chart yet, drawn over the chart at
// half strength. It is data of its own, never put into the wrapper's TcData: the screen shows the chart's picture and the picture with what waits, mixed half and half, so
// what is on the chart is as it was and what waits is there at half strength in its own shape. Everything that leaves the screen (GetBitmap, the pictures made in the
// background, the 2D chart a failed render falls back to) is made from TcData alone and cannot hold it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.ComponentModel;
using System.Linq;
using SparksToothChart.Wpf3D;

namespace SparksToothChart {
	public partial class ToothChartWrapper {
		private ToothChartData _tcDataPending;
		private ToothChartLayerCache _layerCachePending;

		///<summary>The chart as it would be with what waits, painted into data of its own (another wrapper's TcData); null when nothing waits.</summary>
		[Browsable(false)]
		public ToothChartData TcDataPending {
			get {
				return _tcDataPending;
			}
		}

		///<summary>Shows what waits over the chart at half strength, or takes it away (null). On screen only.</summary>
		public void SetPending(ToothChartData tcDataPending) {
			if(tcDataPending==tcData) {
				throw new ArgumentException("What waits is never the chart's own data.",nameof(tcDataPending));
			}
			bool wasPending=_tcDataPending!=null;
			_tcDataPending=tcDataPending;
			if(_engine==ToothChartEngine.Simple2D) {
				toothChart2D.TcDataPending=tcDataPending;
				if(wasPending || tcDataPending!=null) {
					SyncPending();
					Invalidate();
				}
				return;
			}
			if(!wasPending && tcDataPending==null) {
				return;
			}
			if(!wasPending && toothChartWpfView!=null) {
				//The quick live view draws one scene; the image host shows the mixed picture while something waits, and the live view comes back after it.
				DisposeWpfLiveView();
				toothChartImageHost.ClearImage();
				toothChartImageHost.Visible=true;
			}
			if(tcDataPending==null) {
				_layerCachePending?.Dispose();
				_layerCachePending=null;
			}
			_isWpfScreenStale=true;
			PostWpfRebuildIfShown();
		}

		///<summary>The chart's size, colours and selected teeth are the same in both pictures, or they would be drawn at half strength too.</summary>
		private void SyncPending() {
			if(_tcDataPending==null) {
				return;
			}
			_tcDataPending.SizeControl=tcData.SizeControl;
			_tcDataPending.ColorBackground=tcData.ColorBackground;
			_tcDataPending.ColorText=tcData.ColorText;
			_tcDataPending.ColorTextHighlight=tcData.ColorTextHighlight;
			_tcDataPending.ColorBackHighlight=tcData.ColorBackHighlight;
			_tcDataPending.Font=tcData.Font;
			_tcDataPending.IsOrthoMode=tcData.IsOrthoMode;
			_tcDataPending.ToothNumberingNomenclature=tcData.ToothNumberingNomenclature;
			foreach(string toothID in _tcDataPending.SelectedTeeth.Except(tcData.SelectedTeeth).ToList()) {
				_tcDataPending.SetSelected(toothID,false);
			}
			foreach(string toothID in tcData.SelectedTeeth.Except(_tcDataPending.SelectedTeeth).ToList()) {
				_tcDataPending.SetSelected(toothID,true);
			}
		}

		///<summary>The scene with what waits, for the image host; null when nothing does.</summary>
		private ToothScene BuildPendingScene() {
			if(_tcDataPending==null) {
				return null;
			}
			SyncPending();
			if(_layerCachePending==null) {
				_layerCachePending=new ToothChartLayerCache();
			}
			toothChartImageHost.LayerCachePending=_layerCachePending;
			return ToothSceneBuilder.Build(_tcDataPending);
		}
	}
}
