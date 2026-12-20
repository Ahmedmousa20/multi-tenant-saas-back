using Core.Models.Generic;

namespace Core.Models.Store
{
    // A storefront category. A sub category has the id of its main category; a main category has null.
    public class StoreCategoryModel : BaseLookupModel
    {
        public int? ParentId { get; set; }
    }
}
