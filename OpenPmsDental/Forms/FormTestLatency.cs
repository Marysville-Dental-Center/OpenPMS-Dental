using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;
using System.Diagnostics;

namespace OpenPmsDental {
	public partial class FormTestLatency:FormODBase {
		public FormTestLatency() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormTestLatency_Load(object sender,EventArgs e) {
			//Average latency (Open Dental 26.2, P262-TOOLS): the number of round trips starts at the default each time the window opens.
			textAverageCount.MinVal=LatencyMeasure.COUNT_MIN;
			textAverageCount.MaxVal=LatencyMeasure.COUNT_MAX;
			textAverageCount.Value=LatencyMeasure.COUNT_DEFAULT;
			if(ApiLists.IsOn()) {//READS-SETUP: the program asks no database
				label1.Text=Lan.g(this,"Roundtrip time for a very small question to the OpenPMS API.");
				label3.Text=Lan.g(this,"For a larger question.  The latency time is already subtracted.");
				labelAverageExplain.Text=Lan.g(this,"Average of several round trips of the same small question.");
			}
		}

		///<summary>The questions to the OpenPMS API are asked away from the window's thread. False when it didn't answer, which was shown.</summary>
		private bool TryMeasure(Action action) {
			if(!ApiLists.IsOn()) {
				Cursor=Cursors.WaitCursor;
				try {
					action();
				}
				finally {
					Cursor=Cursors.Default;
				}
				return true;
			}
			ApiException apiException=null;
			UI.ProgressWin progressWin=new UI.ProgressWin();
			progressWin.ShowCancelButton=false;
			progressWin.StartingMessage=Lan.g(this,"Asking the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					action();
				}
				catch(ApiException ex) {//caught here: ProgressWin throws the inner exception in its place
					apiException=ex;
				}
			};
			progressWin.ShowDialog();
			if(apiException!=null) {
				ApiLog.Write("Test Latency: no answer: "+apiException.ToLogLine());
				MsgBox.Show(SetupListRefusal.GetText(apiException));
				return false;
			}
			return true;
		}

		///<summary>Runs the small latency query the chosen number of times and shows the average, fastest and slowest round trip.</summary>
		private void butAverage_Click(object sender,EventArgs e) {
			if(!textAverageCount.IsValid()) {
				MsgBox.Show(this,"Enter a number of round trips from 1 to 1000.");
				return;
			}
			LatencyResult latencyResult=null;
			int count=textAverageCount.Value;
			if(!TryMeasure(() => latencyResult=LatencyMeasure.MeasureDatabase(count))) {
				return;
			}
			textAverage.Text=LatencyResult.Format(latencyResult.AverageMs);
			textAverageMin.Text=LatencyResult.Format(latencyResult.MinMs);
			textAverageMax.Text=LatencyResult.Format(latencyResult.MaxMs);
		}

		private void butLatency_Click(object sender,EventArgs e) {
			Stopwatch stopwatch = new Stopwatch();
			bool isMeasured=TryMeasure(() => {
				stopwatch.Start();
				LatencyMeasure.Ask();//a nice short query and small dataset.
				stopwatch.Stop();
			});
			if(isMeasured) {
				textLatency.Text=stopwatch.ElapsedMilliseconds.ToString();
			}
		}

		private void butSpeed_Click(object sender, EventArgs e){
			Stopwatch stopwatch = new Stopwatch();
			long latency=0;
			bool isMeasured=TryMeasure(() => {
				stopwatch.Start();
				LatencyMeasure.Ask();//a nice short query and small dataset.
				stopwatch.Stop();
				latency=stopwatch.ElapsedMilliseconds;
				stopwatch.Restart();
				Prefs.RefreshCache();
				stopwatch.Stop();
			});
			if(isMeasured) {
				long speed=stopwatch.ElapsedMilliseconds-latency;
				textSpeed.Text=speed.ToString();
			}
		}
	
	}
}