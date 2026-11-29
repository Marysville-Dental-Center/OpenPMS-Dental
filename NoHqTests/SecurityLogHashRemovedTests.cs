using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace NoHqTests {
	///<summary>The security log's hash is removed (SECLOGHASH, docs/specs/remove-security-log-hash.md): the program neither writes nor checks
	///securityloghash rows, and the Audit Trail draws no entry in red. The table type, its CRUD and the methods that only move rows stay: the table
	///is Open Dental's schema. No database or network connection needed.</summary>
	[TestClass]
	public class SecurityLogHashRemovedTests {
		private const BindingFlags ALL_DECLARED=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly;

		[TestMethod]
		public void TheHashCode_IsGone() {
			string[] arrayNames=typeof(SecurityLogHashes).GetMembers(ALL_DECLARED).Select(x => x.Name)
				.Where(x => x=="GetHashString" || x=="InsertSecurityLogHash" || x=="InsertSecurityLogHashNoCache").Distinct().ToArray();
			Assert.AreEqual(0,arrayNames.Length,"SecurityLogHashes: "+string.Join(", ",arrayNames));
			Assert.IsNull(typeof(SecurityLog).GetField("LogHash"),"SecurityLog.LogHash: nothing reads the hash any more.");
		}

		[TestMethod]
		public void TheTableTypeAndItsCrud_Stay() {
			Assert.IsNotNull(typeof(SecurityLogHash).GetField("SecurityLogNum"),"securityloghash is a table of Open Dental's schema and stays.");
			Assert.IsNotNull(typeof(SecurityLogHash).GetField("LogHash"));
			Assert.IsNotNull(typeof(SecurityLog).Assembly.GetType("OpenPmsDentalBusiness.Crud.SecurityLogHashCrud"),"The generated CRUD stays.");
			foreach(string name in new[] { "GetOne","Insert","InsertNoCache","InsertMany","DeleteWithMaxPriKey","DeleteForSecurityLogEntries" }) {
				Assert.IsTrue(typeof(SecurityLogHashes).GetMember(name,ALL_DECLARED).Length>0,"SecurityLogHashes."+name+" moves rows and stays.");
			}
		}

		///<summary>FormAudit gets its rows from AuditTrailGrid (tested in BAUDITTests) and colours none of them.</summary>
		[TestMethod]
		public void TheAuditTrail_ColoursNoEntry() {
			string path=Path.Combine(RemovedAssembliesTests.GetRepositoryRoot(),"OpenPmsDental","Forms","FormAudit.cs");
			string source=File.ReadAllText(path);
			Assert.IsFalse(source.Contains("SecurityLogHashes"),path+" must not use the security log's hash.");
			Assert.IsFalse(Regex.IsMatch(source,@"\.ColorText\s*="),path+" must not colour a row.");
			StringAssert.Contains(source,"AuditTrailGrid.MakeRow(");
		}
	}
}
