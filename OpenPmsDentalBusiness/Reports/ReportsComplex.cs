using CodeBase;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Runtime.ExceptionServices;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	public class ReportsComplex {

		///<summary>Gets a table of data using normal permissions.</summary>
		public static DataTable GetTable(string command) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),command);
			}
			return Db.GetTable(command);
		}

		///<summary>Names what has no provider or no clinic: an empty value in one of the columns becomes "Unassigned" (owner, 2026-12-27). Gives the same table back.</summary>
		public static DataTable SetUnassigned(DataTable table,params string[] arrayColumns) {
			Meth.NoCheckMiddleTierRole();
			string unassigned=Lans.g("FormReportsMore","Unassigned");
			for(int i=0;i<table.Rows.Count;i++) {
				for(int j=0;j<arrayColumns.Length;j++) {
					if(table.Columns.Contains(arrayColumns[j]) && table.Rows[i][arrayColumns[j]].ToString()=="") {
						table.Rows[i][arrayColumns[j]]=unassigned;
					}
				}
			}
			return table;
		}

		///<summary>For a report that adds up by clinic: a clinic number below 0 in the columns becomes 0, no clinic, as earlier versions and imports stored -1 for it
		///(Clinics.GetInClinics). Gives the same data back.</summary>
		public static DataSet SetNoClinic(DataSet dataSet,string column) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<dataSet.Tables.Count;i++) {
				DataTable table=dataSet.Tables[i];
				for(int j=0;table.Columns.Contains(column) && j<table.Rows.Count;j++) {
					if(PIn.Long(table.Rows[j][column].ToString())<0) {
						table.Rows[j][column]=0;
					}
				}
			}
			return dataSet;
		}

		///<summary>The database adds amounts as binary numbers, so a sum that ends in half a cent (old amounts can have half cents) may come just below it, and a total is then a cent less than its own
		///parts. Takes that away, in place.</summary>
		public static void RoundSums(DataSet dataSet) {
			Meth.NoCheckMiddleTierRole();
			foreach(DataTable table in dataSet.Tables) {
				foreach(DataColumn column in table.Columns.Cast<DataColumn>().Where(x => x.DataType==typeof(double))) {
					foreach(DataRow row in table.Rows) {
						if(row[column]!=DBNull.Value) {
							row[column]=Math.Round((double)row[column],4);
						}
					}
				}
			}
		}

		///<summary>With all clinics: the list, then each clinic that has rows but is not in it (one that is gone), by its number, without a name. So the tables by clinic have every amount that the
		///totals have. column: the number of the clinic in the tables of dataSet.</summary>
		public static List<Clinic> AddClinicsGone(List<Clinic> listClinics,bool hasAllClinics,DataSet dataSet,string column) {
			Meth.NoCheckMiddleTierRole();
			if(!hasAllClinics || listClinics.Count==0) {
				return listClinics;
			}
			IEnumerable<long> clinicNumsGone=dataSet.Tables.Cast<DataTable>().Where(x => x.Columns.Contains(column)).SelectMany(x => x.Rows.Cast<DataRow>()).Select(x => PIn.Long(x[column].ToString()))
				.Distinct().Except(listClinics.Select(x => x.ClinicNum)).OrderBy(x => x);
			return listClinics.Concat(clinicNumsGone.Select(x => new Clinic { ClinicNum=x,Abbr="",Description="" })).ToList();
		}

		///<summary>Wrapper method to call the passed-in func in a seperate thread connected to the reporting server.
		///This method should only be used for SELECT, with the exception DashboardAR. Using this for create/update/delete may cause duplicates.
		///The return type of this function is whatever the return type of the method you passed in is.
		///Throws an exception if anything went wrong executing func within the thread.</summary>
		///<param name="doRunOnReportServer">If this false, the func will run against the currently connected server.</param>
		public static T RunFuncOnReportServer<T>(Func<T> func,bool doRunOnReportServer=true) {
			if(!doRunOnReportServer) {
				return func();
			}
			Exception ex=null;
			ODThread threadGetTable = new ODThread(new ODThread.WorkerDelegate((ODThread o) => {
				DataAction.Run(() => { o.Tag=func(); } //set the tag to the func's output.
					,ConnectionNames.DentalOfficeReportServer); //run on the report server. if not set up, automatically runs on the current server.
			}));
			threadGetTable.AddExceptionHandler(new ODThread.ExceptionDelegate((Exception e) => {
				ex=e;
			}));
			threadGetTable.Name="ReportComplexGetTableThread";
			threadGetTable.Start(true);
			threadGetTable.Join(Timeout.Infinite);
			//Now that we are back on the main thread, it is now safe to throw exceptions.
			if(ex!=null) {
				ExceptionDispatchInfo.Capture(ex.InnerException??ex).Throw();//This preserves the stack trace of the InnerException.
			}
			return (T)threadGetTable.Tag;
		}

		///<summary>Wrapper method to call the passed-in func in a separate thread connected to the read-only server.
		///This method should only be used for SELECT, with the exception DashboardAR. Using this for create/update/delete may cause duplicates.
		///The return type of this function is whatever the return type of the method you passed in is.
		///Throws an exception if anything went wrong executing func within the thread.</summary>
		public static T RunFuncOnReadOnlyServer<T>(Func<T> func,bool doRunOnReadOnlyServer=true) {
			if(!doRunOnReadOnlyServer || ReplicationDelay.IsReadFromPrimaryRequired()) {//B-SERVER: read delay after a write
				return func();
			}
			Exception ex=null;
			ODThread threadGetTable = new ODThread(new ODThread.WorkerDelegate((ODThread o) => {
				DataAction.Run(() => { o.Tag=func(); } //set the tag to the func's output.
					,ConnectionNames.DentalOfficeReadOnlyServer); //run on the read-only server. if not set up, automatically runs on the current server.
			}));
			threadGetTable.AddExceptionHandler(new ODThread.ExceptionDelegate((Exception e) => {
				ex=e;
				if(!string.IsNullOrWhiteSpace(PrefC.GetString(PrefName.ReadOnlyServerCompName))
					|| !string.IsNullOrWhiteSpace(PrefC.GetString(PrefName.ReadOnlyServerURI))) 
				{ 
					//add wording to the InnerException to let the user know that it's a problem with the Read-only server.
					ex=new Exception("Read-Only Server Error",new Exception("An error occurred while trying to use the Read-Only Server.\n\n"+e.Message,e));
					Logger.LogToPath(MiscUtils.GetExceptionText(ex),LogPath.Threads,LogPhase.Unspecified);
				}
			}));
			threadGetTable.Name="ReadOnlyComplexGetTableThread";
			threadGetTable.Start(true);
			threadGetTable.Join(Timeout.Infinite);
			//Now that we are back on the main thread, it is now safe to throw exceptions.
			if(ex!=null) {
				ExceptionDispatchInfo.Capture(ex.InnerException??ex).Throw();//This preserves the stack trace of the InnerException.
			}
			return (T)threadGetTable.Tag;
		}

	}
}
