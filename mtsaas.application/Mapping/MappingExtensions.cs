using AutoMapper;
using Core.Entities;

namespace Services.Mapping
{
    public static class MappingExtensions
    {
        // For Model -> Entity maps: the key, the audit fields and the concurrency token are never taken from the client.
        // (The id is used to load the entity, the audit fields are filled by ApplicationDBContext,
        // and the row version is compared by GenericService.UpdateAsync.)
        public static IMappingExpression<TSource, TDestination> IgnoreBaseFields<TSource, TDestination>(
            this IMappingExpression<TSource, TDestination> mapping)
            where TDestination : TransactionEntityBase
        {
            return mapping
                .ForMember(destination => destination.Id, options => options.Ignore())
                .ForMember(destination => destination.CreatedAt, options => options.Ignore())
                .ForMember(destination => destination.CreatedByUserId, options => options.Ignore())
                .ForMember(destination => destination.UpdatedAt, options => options.Ignore())
                .ForMember(destination => destination.UpdatedByUserId, options => options.Ignore())
                .ForMember(destination => destination.RowVersion, options => options.Ignore());
        }
    }
}
