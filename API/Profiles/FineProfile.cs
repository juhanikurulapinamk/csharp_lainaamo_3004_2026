
using API.Dtos;
using API.Models;
using AutoMapper;

namespace API.Profiles
{
    public class FineProfile : Profile
    {
        public FineProfile()
        {
            CreateMap<Fine, FineDto>();
        }
    }
}