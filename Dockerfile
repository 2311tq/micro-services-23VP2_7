# См. статью по ссылке https://aka.ms/customizecontainer, чтобы узнать как настроить контейнер отладки и как Visual Studio использует этот Dockerfile для создания образов для ускорения отладки.

FROM debian:12-slim
RUN apt-get update && apt-get install -y openssh-server nano sudo
RUN mkdir -p /var/run/sshd
RUN useradd -m -s /bin/bash student && echo "student:student" | chpasswd
RUN echo "student ALL=(ALL) NOPASSWD:ALL" >> /etc/sudoers
EXPOSE 22
CMD ["/usr/sbin/sshd", "-D"]