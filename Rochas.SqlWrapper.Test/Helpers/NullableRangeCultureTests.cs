using System;
using System.Globalization;
using System.Linq;
using Xunit;
using Rochas.Data.Specification.Enums;
using Rochas.SqlWrapper.Helpers;

namespace Rochas.SqlWrapper.Test
{
    // Regressão 1.5.6: [RangeFilter] em tipos anuláveis (double?/decimal?/DateTime?)
    // e literais numéricos invariantes no WHERE sob culturas com vírgula decimal (pt-BR).
    public class NullableRangeCultureTests
    {
        private sealed class NullableKeyEntity
        {
            [System.ComponentModel.DataAnnotations.Key]
            public Guid? Id { get; set; }

            public string Name { get; set; }
        }

        private static T WithPtBr<T>(Func<T> action)
        {
            var previousCulture = CultureInfo.CurrentCulture;
            var previousUiCulture = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
                CultureInfo.CurrentUICulture = new CultureInfo("pt-BR");
                return action();
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
                CultureInfo.CurrentUICulture = previousUiCulture;
            }
        }

        #region Nullable ranges

        [Fact]
        public void Query_AllNullNullableRanges_NoExceptionNoBetween()
        {
            var filter = new NullableRangeEntity();

            var result = EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);

            Assert.NotNull(result);
            Assert.DoesNotContain("BETWEEN", result);
            var whereIndex = result.IndexOf("WHERE", StringComparison.OrdinalIgnoreCase);
            var where = whereIndex >= 0 ? result.Substring(whereIndex) : string.Empty;
            Assert.DoesNotContain("latitude", where, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Query_NullableRange_OnlyFrom_UsesGreaterOrEqualInvariant()
        {
            var result = WithPtBr(() =>
            {
                var filter = new NullableRangeEntity { Latitude = -23.5 };
                return EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);
            });

            Assert.Contains("latitude", result);
            Assert.Contains(">= -23.5", result);
            Assert.DoesNotContain("BETWEEN", result);
            Assert.DoesNotContain("-23,5", result);
        }

        [Fact]
        public void Query_NullableRange_OnlyTo_UsesLessOrEqualInvariant()
        {
            var result = WithPtBr(() =>
            {
                var filter = new NullableRangeEntity { LatitudeEnd = -23.6 };
                return EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);
            });

            Assert.Contains("latitude", result);
            Assert.Contains("<= -23.6", result);
            Assert.DoesNotContain("BETWEEN", result);
            Assert.DoesNotContain("-23,6", result);
        }

        [Fact]
        public void Query_NullableRange_BothBounds_UsesBetweenInvariant()
        {
            var result = WithPtBr(() =>
            {
                var filter = new NullableRangeEntity { Latitude = -23.6, LatitudeEnd = -23.5 };
                return EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);
            });

            Assert.Contains("BETWEEN -23.6 AND -23.5", result);
            Assert.DoesNotContain("-23,6", result);
            Assert.DoesNotContain("-23,5", result);
        }

        [Fact]
        public void Query_NullableDecimalRange_OnlyFrom_PtBr_UsesDot()
        {
            var result = WithPtBr(() =>
            {
                var filter = new NullableRangeEntity { Score = 1.75m };
                return EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);
            });

            Assert.Contains("score", result);
            Assert.Contains(">= 1.75", result);
            Assert.DoesNotContain("1,75", result);
        }

        [Fact]
        public void Query_NullableDateRange_OnlyFrom_UsesGreaterOrEqualQuoted()
        {
            var filter = new NullableRangeEntity { Moment = new DateTime(2026, 1, 15) };

            var result = EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);

            Assert.Contains("moment", result);
            Assert.Contains(">= '2026-01-15'", result);
            Assert.DoesNotContain("BETWEEN", result);
        }

        [Fact]
        public void Query_NullableDateRange_OnlyTo_UsesLessOrEqualQuoted()
        {
            var filter = new NullableRangeEntity { MomentEnd = new DateTime(2026, 1, 31) };

            var result = EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);

            Assert.Contains("moment", result);
            Assert.Contains("<= '2026-01-31'", result);
            Assert.DoesNotContain("BETWEEN", result);
        }

        [Fact]
        public void Query_NullableDateRange_BothBounds_UsesBetweenQuoted()
        {
            var filter = new NullableRangeEntity
            {
                Moment = new DateTime(2026, 1, 15),
                MomentEnd = new DateTime(2026, 1, 31)
            };

            var result = EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);

            Assert.Contains("BETWEEN '2026-01-15' AND '2026-01-31'", result);
        }

        #endregion

        #region Invariant literals (equality)

        [Fact]
        public void Query_DateTimeEquality_PtBr_QuotedIso()
        {
            var result = WithPtBr(() =>
            {
                var filter = new NullableRangeEntity { CreatedAt = new DateTime(2026, 1, 15, 10, 30, 0) };
                return EntitySqlParser.ParseEntity(filter, DatabaseEngine.SQLite, PersistenceAction.Query, filter);
            });

            Assert.Contains("created_at", result);
            Assert.Contains("= '2026-01-15 10:30:00'", result);
        }

        #endregion

        #region EntityReflector range extraction

        [Fact]
        public void GetEntityRangeFilter_AllNull_SkipsEntries()
        {
            var entity = new NullableRangeEntity();
            var props = typeof(NullableRangeEntity).GetProperties();

            var ranges = EntityReflector.GetEntityRangeFilter(entity, props);

            Assert.NotNull(ranges);
            Assert.DoesNotContain("latitude", ranges.Keys);
            Assert.DoesNotContain("score", ranges.Keys);
            Assert.DoesNotContain("moment", ranges.Keys);
        }

        [Fact]
        public void GetEntityRangeFilter_OneBound_ReturnsEntry()
        {
            var entity = new NullableRangeEntity { LatitudeEnd = -23.6 };
            var props = typeof(NullableRangeEntity).GetProperties();

            var ranges = EntityReflector.GetEntityRangeFilter(entity, props);

            Assert.True(ranges.ContainsKey("latitude"));
            Assert.Null(ranges["latitude"][0]);
            Assert.Equal(-23.6, ranges["latitude"][1]);
        }

        #endregion

        #region Persistence action with nullable key

        [Fact]
        public void SetPersistenceAction_NullNullableKey_ReturnsAdd()
        {
            var keyProp = typeof(NullableKeyEntity).GetProperties().First(p => p.Name == "Id");
            var entity = new NullableKeyEntity();

            Assert.Equal(PersistenceAction.Add, EntitySqlParser.SetPersistenceAction(entity, keyProp));

            entity.Id = Guid.NewGuid();
            Assert.Equal(PersistenceAction.Update, EntitySqlParser.SetPersistenceAction(entity, keyProp));
        }

        #endregion
    }
}
