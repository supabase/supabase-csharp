using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Supabase.Postgrest.Extensions;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;

namespace Supabase.Postgrest.Attributes
{
    /// <summary>
    /// Marks a property that holds the rows of a related table, embedded in the results through a foreign key.
    /// See <see href="https://postgrest.org/en/stable/references/api/resource_embedding.html"/>.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// [Table("messages")]
    /// class Message : BaseModel
    /// {
    ///     [PrimaryKey("id")]
    ///     public int Id { get; set; }
    ///
    ///     [Reference(typeof(User), ReferenceAttribute.JoinType.Left)]
    ///     public User? User { get; set; }
    /// }
    /// ]]></code>
    /// </example>
    [AttributeUsage(AttributeTargets.Property)]
    public class ReferenceAttribute : Attribute
    {
        /// <summary>
        /// Specifies the Join type on this reference. PostgREST only allows for a LEFT join and an INNER join.
        /// </summary>
        public enum JoinType
        {
            /// <summary>
            /// INNER JOIN: returns rows when there is a match on both the source and the referenced tables.
            /// </summary>
            Inner,

            /// <summary>
            /// LEFT JOIN: returns all rows from the source table, even if there are no matches in the referenced table
            /// </summary>
            Left
        }

        /// <summary>
        /// The model of the related table.
        /// </summary>
        public Type Model { get; }

        /// <summary>
        /// The name the related rows are embedded under when <see cref="ForeignKey"/> is set; otherwise they are embedded
        /// under <see cref="TableName"/>. Defaults to the name of the property.
        /// </summary>
        public string? ColumnName { get; private set; }

        /// <summary>
        /// The foreign key constraint or column to embed through, needed when the tables are related by more than one.
        /// </summary>
        public string? ForeignKey { get; private set; }

        /// <summary>
        /// The name of the related table, from the <see cref="TableAttribute"/> of <see cref="Model"/>, or its class name.
        /// </summary>
        public string TableName { get; }

        /// <summary>
        /// The columns selected from the related table, filled in when a table query reads the model.
        /// </summary>
        public List<string> Columns { get; private set; } = new();

        /// <summary>
        /// Whether inserts leave the related rows out. Always true.
        /// </summary>
        public bool IgnoreOnInsert { get; private set; }

        /// <summary>
        /// Whether updates leave the related rows out. Always true.
        /// </summary>
        public bool IgnoreOnUpdate { get; private set; }

        /// <summary>
        /// Whether reads of the model embed the related rows. Defaults to true.
        /// </summary>
        public bool IncludeInQuery { get; }

        /// <summary>
        /// Whether the embed is an inner join, which leaves out the top-level rows that have no related row.
        /// </summary>
        public bool UseInnerJoin { get; }

        /// <summary>Marks the property as holding the rows of the table <paramref name="model"/> maps, joined as <paramref name="joinType"/> says.</summary>
        /// <param name="model">The model of the related table, derived from <see cref="BaseModel"/>.</param>
        /// <param name="joinType">Whether the embed is an inner or a left join.</param>
        /// <param name="includeInQuery">Whether reads of the model embed the related rows.</param>
        /// <param name="columnName">The name the related rows are embedded under when <paramref name="foreignKey"/> is set. Defaults to the name of the property.</param>
        /// <param name="foreignKey">The foreign key constraint or column to embed through, needed when the tables are related by more than one.</param>
        /// <exception cref="PostgrestException"><paramref name="model"/> does not derive from <see cref="BaseModel"/>.</exception>
        public ReferenceAttribute(Type model, JoinType joinType, bool includeInQuery = true,
            [CallerMemberName] string columnName = "", string? foreignKey = null)
            : this(model, includeInQuery, joinType == JoinType.Inner, columnName,
                foreignKey)
        {
        }

        /// <summary>Marks the property as holding the rows of the table <paramref name="model"/> maps.</summary>
        /// <param name="model">The model of the related table, derived from <see cref="BaseModel"/>.</param>
        /// <param name="includeInQuery">Whether reads of the model embed the related rows.</param>
        /// <param name="useInnerJoin">Whether the embed is an inner join, which leaves out the top-level rows that have no related row.</param>
        /// <param name="columnName">The name the related rows are embedded under when <paramref name="foreignKey"/> is set. Defaults to the name of the property.</param>
        /// <param name="foreignKey">The foreign key constraint or column to embed through, needed when the tables are related by more than one.</param>
        /// <exception cref="PostgrestException"><paramref name="model"/> does not derive from <see cref="BaseModel"/>.</exception>
        public ReferenceAttribute(Type model, bool includeInQuery = true, bool useInnerJoin = true,
            [CallerMemberName] string? columnName = null, string? foreignKey = null)
        {
            if (!IsDerivedFromBaseModel(model))
                throw new PostgrestException("ReferenceAttribute must be used with Postgrest BaseModels.")
                    { Reason = FailureHint.Reason.InvalidArgument };

            Model = model;
            IncludeInQuery = includeInQuery;
            IgnoreOnInsert = true;
            IgnoreOnUpdate = true;
            ColumnName = columnName;
            UseInnerJoin = useInnerJoin;
            ForeignKey = foreignKey;

            var attr = GetCustomAttribute(model, typeof(TableAttribute));
            TableName = attr is TableAttribute tableAttr ? tableAttr.Name : model.Name;
        }

        internal void ParseProperties(List<ReferenceAttribute>? seenRefs = null)
        {
            seenRefs ??= new List<ReferenceAttribute>();

            ParseColumns(ref seenRefs);
            ParseRelationships(seenRefs);
        }

        private void ParseColumns(ref List<ReferenceAttribute> seenRefs)
        {
            foreach (var property in Model.GetProperties())
            {
                var attrs = property.GetCustomAttributes(true);

                foreach (var item in attrs)
                {
                    switch (item)
                    {
                        case ColumnAttribute colAttr:
                            Columns.Add(colAttr.ColumnName);
                            break;
                        case PrimaryKeyAttribute pkAttr:
                            Columns.Add(pkAttr.ColumnName);
                            break;
                    }
                }
            }
        }

        /// <inheritdoc />
        public override bool Equals(object? obj)
        {
            if (obj is ReferenceAttribute attribute)
            {
                return TableName == attribute.TableName && ColumnName == attribute.ColumnName &&
                       Model == attribute.Model;
            }

            return false;
        }


        /// <summary>
        /// Parses relationships that exist on this model. Called by <see cref="ParseProperties"/>
        /// </summary>
        /// <param name="seenRefs"></param>
        private void ParseRelationships(List<ReferenceAttribute> seenRefs)
        {
            foreach (var property in Model.GetProperties())
            {
                var attrs = property.GetCustomAttributes(true);

                foreach (var attr in attrs)
                {
                    if (attr is not ReferenceAttribute { IncludeInQuery: true } refAttr) continue;

                    if (seenRefs.FirstOrDefault(r => r.Equals(refAttr)) != null) continue;

                    seenRefs.Add(refAttr);
                    refAttr.ParseProperties(seenRefs);

                    if (!string.IsNullOrEmpty(refAttr.ForeignKey))
                    {
                        Columns.Add(UseInnerJoin
                            ? $"{refAttr.ColumnName}:{refAttr.ForeignKey}!inner({string.Join(",", refAttr.Columns.ToArray())})"
                            : $"{refAttr.ColumnName}:{refAttr.ForeignKey}({string.Join(",", refAttr.Columns.ToArray())})");
                    }
                    else
                    {
                        Columns.Add(UseInnerJoin
                            ? $"{refAttr.TableName}!inner({string.Join(",", refAttr.Columns.ToArray())})"
                            : $"{refAttr.TableName}({string.Join(",", refAttr.Columns.ToArray())})");
                    }
                }
            }
        }

        private static bool IsDerivedFromBaseModel(Type type) =>
            type.GetInheritanceHierarchy().Any(t => t == typeof(BaseModel));
    }
}