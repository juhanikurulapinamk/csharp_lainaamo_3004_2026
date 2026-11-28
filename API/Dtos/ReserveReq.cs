
using System.ComponentModel.DataAnnotations;

namespace API.Dtos
{
    public class ReserveReq
    {
        [Range(1, int.MaxValue)]
        public int ItemId { get; set; }
    }
}