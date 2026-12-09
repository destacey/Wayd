namespace Wayd.Common.Domain.Interfaces;

/// <summary>
/// Marks an entity for system auditing: the database context gives it shadow <c>SystemCreated</c>,
/// <c>SystemCreatedBy</c>, <c>SystemLastModified</c> and <c>SystemLastModifiedBy</c> columns, stamps them on
/// save, and writes an audit-trail row for every insert, update and delete.
/// </summary>
public interface ISystemAuditable
{
}
