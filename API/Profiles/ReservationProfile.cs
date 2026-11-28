
using API.Dtos;
using API.Models;
using AutoMapper;

namespace API.Profiles
{
    public class ReservationProfile : Profile
    {
        public ReservationProfile()
        {
            CreateMap<Reservation, ReservationDto>();
        }
    }
}