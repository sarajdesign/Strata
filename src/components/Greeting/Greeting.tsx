import React from 'react';
import styles from './Greeting.module.css';

interface GreetingProps {
  name: string;
  message?: string;
}

const Greeting: React.FC<GreetingProps> = ({ name, message }) => {
  return (
    <div className={styles.container}>
      <h1 className={styles.title}>Hello, {name}!</h1>
      {message && <p className={styles.message}>{message}</p>}
    </div>
  );
};

export default Greeting;